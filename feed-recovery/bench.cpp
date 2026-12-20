#include "receiver.hpp"
#include <atomic>
using Clock = chrono::steady_clock;
static I ns() {
  return chrono::duration_cast<chrono::nanoseconds>(
             Clock::now().time_since_epoch())
      .count();
}
struct Sample {
  I planned = 0, sent[2] = {-1, -1}, arrival[2] = {-1, -1}, replay = -1,
    release = -1, detected = -1, scheduledWake = -1;
};
struct Trial {
  int id, rate, limit, repeat;
  string mode, loss;
};
static void trial(const Trial &t, ostream &trace, ostream &log,
                  ostream &trials) {
  const int count = t.rate;
  auto cp = Checkpoint{};
  Receiver r(cp);
  r.limit = t.limit;
  vector<string> data;
  vector<Sample> raw(count);
  int offset = 1901 % 2;
  for (int i = 0; i < count; i++) {
    string seq = to_string(i + 16);
    string pair = (i + offset) % 2 ? "A,B" : "B,A";
    data.push_back("v1,S1,E1," + seq + ",B" + seq + ",T" + seq + ",FUND," +
                   pair + ",1\n");
  }
  Leg legs[2];
  int copies = t.mode == "single" ? 1 : 2;
  // Warm both sockets and the parser outside the measurement clock.
  for (int i = 0; i < 100; i++) {
    legs[i % copies].send(data[i]);
    check(parse(legs[i % copies].read()).seq == i + 16, "warmup");
  }
  I start = ns() + 10000000, step = 1000000000 / t.rate;
  for (int i = 0; i < count; i++)
    raw[i].planned = i * step;
  auto now = [&]() { return ns() - start; };
  r.onRelease = [&](const Event &e) { raw.at(e.seq - 16).release = now(); };
  atomic<bool> done = false;
  jthread sender([&]() {
    for (int i = 0; i < count; i++) {
      auto &row = raw[i];
      this_thread::sleep_until(
          Clock::time_point(chrono::nanoseconds(start + row.planned)));
      row.scheduledWake = now();
      for (int leg = 0; leg < copies; leg++) {
        if (t.loss == "A100" && !leg && (i + 1) % 100 == 0)
          continue;
        if (t.loss == "burst" && i % 500 >= 249 && i % 500 < 259)
          continue;
        row.sent[leg] = now();
        legs[leg].send(data[i]);
      }
    }
    done = true;
  });
  optional<I> gapSince;
  I gapStart = -1;
  I last = 0;
  while (true) {
    pollfd fds[2] = {{legs[0].fd, POLLIN, 0}, {legs[1].fd, POLLIN, 0}};
    poll(fds, copies, 1);
    for (int leg = 0; leg < copies; leg++)
      if (fds[leg].revents & POLLIN) {
        auto wire = legs[leg].read(0);
        I at = now();
        auto event = parse(wire);
        auto &sample = raw.at(event.seq - 16);
        check(wire == data.at(event.seq - 16), "corrupt datagram");
        sample.arrival[leg] = at;
        last = at;
        r.receive(wire, leg ? "feed_b" : "feed_a");
      }
    if (done && !r.head)
      r.advertise(count + 15);
    if (r.failure.empty() && r.cp.cut < max(r.highest, r.head.value_or(0))) {
      I next = r.cp.cut + 1;
      if (gapStart != next) {
        gapStart = next;
        gapSince = now();
        raw.at(next - 16).detected = *gapSince;
      }
      if (t.mode == "replay" && gapSince && now() - *gapSince >= 5000000) {
        auto [lo, hi] = r.gaps().front();
        log << t.id << ',' << lo << ',' << hi << ',' << *gapSince << ','
            << now() << '\n';
        for (I n = lo; n <= hi; n++) {
          raw.at(n - 16).replay = now();
          r.receive(data.at(n - 16), "replay");
        }
      }
    }
    if (done && now() >= 1000000000 &&
        ((now() - last > 12000000) || now() > 1100000000))
      break;
  }
  sender.join();
  I end = now();
  if (r.failure.empty() && r.cp.cut != count + 15)
    r.failure = "DRAIN_TIMEOUT";
  // Compare every released record and a separate parity-based position
  // reference.
  for (size_t i = 0; i < r.released.size(); i++)
    check(r.released[i].wire() == data[i], "published order");
  I delta = r.released.size() % 2;
  check(r.cp.pos.at({"FUND", "A"}) == 50 - delta &&
            r.cp.pos.at({"FUND", "B"}) == 30 + delta &&
            r.cp.pos.at({"FUND", "C"}) == 20,
        "position reference");
  trials << t.id << ',' << t.rate << ',' << t.mode << ',' << t.loss << ','
         << t.limit << ',' << t.repeat << ',' << end << ',' << r.state() << ','
         << (r.failure.empty() ? "-" : r.failure) << ',' << r.pending.size()
         << ',' << r.duplicates << '\n';
  for (int i = 0; i < count; i++) {
    auto &s = raw[i];
    trace << t.id << ',' << i + 16 << ',' << s.planned << ',' << s.scheduledWake
          << ',' << s.sent[0] << ',' << s.arrival[0] << ',' << s.sent[1] << ','
          << s.arrival[1] << ',' << s.detected << ',' << s.replay << ','
          << s.release << '\n';
  }
}
static vector<string> split(const string &s) {
  istringstream in(s);
  vector<string> row;
  string field;
  while (getline(in, field, ','))
    row.push_back(field);
  return row;
}
static void summarize(const string &dir) {
  ifstream trials(dir + "trials.csv"), trace(dir + "trace.csv");
  ofstream report(dir + "results.csv");
  report << "trial,rate,mode,loss,limit,repeat,expected,released,unresolved,"
            "never_seen,buffered,copies_sent,copies_lost,injected,duplicates,"
            "recovered,late_periods,timeout,p50_ns,p95_ns,p99_ns,max_ns,"
            "goodput_s,achieved_s,physical_s,wake_p99_ns,transport_p99_ns,"
            "reorder_p99_ns,gap_max_ns,state,reason,send_lateness_p99_ns,copy_"
            "period_misses\n";
  string line;
  getline(trials, line);
  getline(trace, line);
  int rows = 0;
  while (getline(trials, line)) {
    auto f = split(line);
    check(f.size() == 11, "trials");
    int count = stoi(f[1]), legs = f[2] == "single" ? 1 : 2;
    vector<I> useful, wake, transit, reorder, sendLate;
    I gapMax = 0;
    int unseen = 0, sent = 0, lost = 0, late = 0, recovered = 0;
    I finish = 0;
    for (int i = 0; i < count; i++) {
      check(bool(getline(trace, line)), "missing sample");
      auto values = split(line);
      check(values.size() == 11 && values[0] == f[0] &&
                stoi(values[1]) == 16 + i,
            "sample order");
      auto n = [&](int k) -> I { return stoll(values[k]); };
      I first = n(9);
      I due = n(2);
      finish = n(3);
      wake.push_back(finish - due);
      late += finish - due >= 1000000000 / count;
      bool seen = false;
      for (int leg = 0; leg < legs; leg++) {
        I start = n(4 + 2 * leg), arrival = n(5 + 2 * leg);
        if (start >= 0) {
          sent++;
          sendLate.push_back(start - due);
          if (arrival < 0)
            lost++;
          else {
            check(arrival >= start, "clock");
            transit.push_back(arrival - start);
            if (first < 0 || arrival < first)
              first = arrival;
            seen = true;
          }
        }
      }
      if (!seen)
        unseen++;
      if (n(10) >= 0) {
        check(first >= 0 && first <= n(10) && i == int(useful.size()),
              "noncontiguous release");
        useful.push_back(n(10) - due);
        reorder.push_back(n(10) - first);
        if (n(9) >= 0 && n(9) == first)
          recovered++;
        if (n(8) >= 0)
          gapMax = max(gapMax, n(10) - n(8));
      }
    }
    auto rank = [](const vector<I> &v, int p) {
      auto q = percentile(v, p);
      return q ? to_string(*q) : "NA";
    };
    auto delivered = useful.size();
    for (int i = 0; i < 6; i++)
      report << f[i] << ',';
    report << count << ',' << delivered << ',' << count - delivered << ','
           << unseen << ',' << f[9] << ',' << sent << ',' << lost << ','
           << legs * count - sent << ',' << f[10] << ',' << recovered << ','
           << late << ',' << (f[8] == "DRAIN_TIMEOUT") << ','
           << rank(useful, 50) << ',' << rank(useful, 95) << ','
           << rank(useful, 99) << ',' << rank(useful, 100) << ','
           << delivered * 1e9 / stoll(f[6]) << ','
           << count * 1e9 / (finish + 1000000000 / count) << ','
           << sent * 1e9 / (finish + 1000000000 / count) << ','
           << rank(wake, 99) << ',' << rank(transit, 99) << ','
           << rank(reorder, 99) << ',' << gapMax << ',' << f[7] << ',' << f[8]
           << ',' << rank(sendLate, 99) << ','
           << count_if(sendLate.begin(), sendLate.end(),
                       [count](I n) { return n >= 1000000000 / count; })
           << '\n';
    rows++;
  }
  check(rows == 108 && !getline(trace, line), "incomplete matrix");
  cout << "PASS " << rows << " trials reconciled\n";
}
int bench(string dir, bool summary) {
  dir += "/";
  if (!summary) {
    ofstream trace(dir + "trace.csv"), log(dir + "replay-requests.csv"),
        trials(dir + "trials.csv");
    trace << "trial,seq,scheduled_ns,wake_ns,sent_a_ns,arrived_a_ns,sent_b_ns,"
             "arrived_b_ns,gap_ns,replay_ns,released_ns\n";
    log << "trial,lo,hi,detected_ns,requested_ns\n";
    trials << "trial,rate,mode,loss,limit,repeat,elapsed_ns,state,reason,"
              "pending,duplicates\n";
    int id = 0;
    for (int rate : {1000, 5000})
      for (int limit : {256, 6000})
        for (string loss : {"healthy", "A100", "burst"})
          for (string mode : {"single", "dual", "replay"})
            for (int trialNo = 1; trialNo <= 3; trialNo++) {
              trial({++id, rate, limit, trialNo, mode, loss}, trace, log,
                    trials);
              if (id % 9 == 0)
                cout << "completed " << id << endl;
            }
  }
  summarize(dir);
  return 0;
}
