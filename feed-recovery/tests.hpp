#pragma once
#include "receiver.hpp"

inline void tests() {
  auto j = journal();
  Checkpoint cp;
  auto vector19 = lines("contracts/v1/EV19.sha256").front();
  check(sha(j[3].wire()) + "\n" == vector19, "golden SHA");
  auto oracle = lines("fixtures/v1/expected-positions.csv");
  auto matches = [&](const Receiver &x) {
    auto &p = x.cp.pos;
    auto a = p.at({"FUND", "A"}), b = p.at({"FUND", "B"}),
         c = p.at({"FUND", "C"});
    return to_string(x.cp.cut) + "," + to_string(a) + "," + to_string(b) + "," +
               to_string(c) + "," + to_string(a + b + c) + "\n" ==
           oracle.at(x.cp.cut - 14);
  };
  auto pass = [](string id, bool ok) {
    check(ok, id);
    cout << "PASS " << id << '\n';
  };
  auto deliver = [&](Receiver &x, initializer_list<int> seq,
                     string leg = "feed_a") {
    for (int n : seq)
      x.receive(j.at(n - 16).wire(), leg);
  };
  auto replay = [&](I a, I b) {
    vector<string> batch;
    for (auto &e : j)
      if (e.seq >= a && e.seq <= b)
        batch.push_back(e.wire());
    return batch;
  };
  auto none = [](I, I) { return vector<string>{}; };
  Virtual time;
  Receiver a(cp);
  deliver(a, {16, 17, 18, 19});
  deliver(a, {16, 17, 18, 19}, "feed_b");
  a.advertise(19);
  pass("F01", a.valid == 8 && a.duplicates == 4 && matches(a) &&
                  a.state() == "CURRENT_THROUGH(19)");
  Receiver b(cp);
  deliver(b, {16, 18});
  check(b.cp.cut == 16, "hold 18");
  time.wait(3);
  deliver(b, {17, 19});
  b.advertise(19);
  b.finish(time, replay);
  pass("F02", b.sequence() == a.sequence() && b.requests.empty());
  Receiver c(cp);
  deliver(c, {16, 18, 19});
  deliver(c, {17}, "feed_b");
  c.advertise(19);
  c.finish(time, replay);
  pass("F03", c.sequence() == a.sequence() && c.requests.empty());
  Receiver d(cp);
  for (auto leg : {"feed_a", "feed_b"})
    deliver(d, {16, 19}, leg);
  d.advertise(19);
  d.finish(time, replay);
  pass("F04", d.requests == vector<Range>{{17, 18}} &&
                  d.sequence() == a.sequence() && matches(d));
  Receiver tail(cp);
  deliver(tail, {16, 17, 18});
  bool highestOnly = tail.cp.cut == tail.highest;
  auto unknown = tail;
  tail.advertise(19);
  auto paused = tail;
  tail.finish(time, none);
  paused.finish(time, replay);
  pass("F05 broken highest-only=CLEAR",
       highestOnly && tail.state() == "INCOMPLETE" &&
           tail.requests.size() == 2 &&
           tail.gaps() == vector<Range>{{19, 19}} &&
           paused.sequence() == a.sequence());
  unknown.finish(time, none);
  pass("F06", unknown.failure == "HEAD_UNKNOWN");
  auto x = a;
  auto forged = j.back();
  forged.units++;
  x.receive(forged.wire(), "feed_b");
  Receiver reuse(cp);
  deliver(reuse, {16});
  auto id = j[1];
  id.id = "EV16";
  reuse.receive(id.wire(), "feed_b");
  pass("F07", x.state() == "CONFLICT" && reuse.state() == "CONFLICT" &&
                  x.original != x.competing && matches(x));
  Receiver tiny(cp);
  tiny.limit = 1;
  deliver(tiny, {18, 19});
  Receiver small(cp);
  small.byteLimit = 5;
  deliver(small, {18});
  vector<string> malformed = {"v2,S1,E1,16,E,T,F,A,B,1\n",
                              "v1,x\n",
                              "v1,S1,E1,16,E,T,F,A,B,9223372036854775808\n",
                              string(1025, 'x'),
                              "v1,S1,E1,16,E,T,F,A,B,0\n",
                              "v1,S1,E1,16,E,T,F,A,B,1\nx",
                              "v1,S1,E1,16,E,T,F,A,B,1.2\n",
                              "v1,S1,E1,16,E,T,F,A,B,\xff\n"};
  for (auto &s : malformed) {
    Receiver bad(cp);
    bad.receive(s, "invalid.txt");
    check(bad.state() == "INCOMPLETE" && bad.cp.cut == 15, "parser");
  }
  Leg oversized;
  oversized.send(string(1025, 'x'));
  bool blocked = false;
  try {
    oversized.read();
  } catch (const exception &e) {
    blocked = string(e.what()) == "UDP_SIZE";
  }
  pass("F08", blocked && tiny.pending.size() == 1 &&
                  tiny.failure.ends_with("RECORD_LIMIT") &&
                  small.failure.ends_with("BYTE_LIMIT"));
  deliver(paused, {19}, "feed_b");
  pass("F09", paused.late == 1 && matches(paused));
  Receiver restarted(Checkpoint{});
  restarted.advertise(19);
  restarted.finish(time, replay);
  auto foreign = j[0];
  foreign.epoch = "E2";
  restarted.receive(foreign.wire(), "foreign");
  pass("F10", matches(restarted) && restarted.failure.ends_with("WRONG_EPOCH"));
  Receiver wrong(cp);
  deliver(wrong, {16, 17, 18});
  auto swapped = j[3];
  swapped.to = "C";
  wrong.receive(swapped.wire(), "feed_b");
  I sum = 0;
  for (auto &kv : wrong.cp.pos)
    sum += kv.second;
  pass("F11", sum == 100 && !matches(wrong));
  Receiver overlap(cp);
  deliver(overlap, {16, 18, 19});
  overlap.advertise(19);
  overlap.finish(time, [&](I lo, I hi) {
    deliver(overlap, {17});
    return replay(lo, hi);
  });
  pass("F12 stalled B, replay races A", overlap.sequence() == a.sequence() &&
                                            overlap.duplicates == 1 &&
                                            matches(overlap));
  Receiver deadline(cp);
  deadline.advertise(19);
  deadline.finish(time, [&](I lo, I hi) {
    time.wait(101);
    return replay(lo, hi);
  });
  pass("deadline and ranks", deadline.failure == "DEADLINE" &&
                                 percentile({1, 2, 3, 4, 100}, 50) == 3 &&
                                 percentile({1, 2, 3, 4, 100}, 99) == 100 &&
                                 !percentile({}, 50));
  Receiver stray(cp);
  deliver(stray, {16, 18, 19});
  stray.advertise(19);
  stray.finish(time, [&](I, I) { return replay(16, 17); });
  check(stray.failure == "replay record 4 OUTSIDE_REQUEST" &&
            stray.cp.cut == 16 && stray.requests.size() == 1,
        "unexpected replay range");
  check(tiny.failure == "feed_a record 2 RECORD_LIMIT",
        "accurate failing arrival");
  auto disputed = x;
  disputed.advertise(15);
  pass("range, diagnostic ordinal and sticky conflict",
       disputed.state() == "CONFLICT");
  for (unsigned seed = 1901; seed < 2001; ++seed) {
    mt19937 rng(seed);
    array<int, 3> ref = {50, 30, 20};
    vector<string> all, copies;
    string ordered;
    for (int i = 0; i < 32; ++i) {
      int u = rng() % 3;
      while (!ref[u])
        u = (u + 1) % 3;
      int v = (u + 1 + rng() % 2) % 3;
      int qty = 1 + rng() % min(5, ref[u]);
      ref[u] -= qty;
      ref[v] += qty;
      string seq = to_string(16 + i);
      string wire = "v1,S1,E1," + seq + ",E" + seq + ",T" + seq + ",FUND," +
                    char('A' + u) + "," + char('A' + v) + "," + to_string(qty) +
                    "\n";
      all.push_back(wire);
      ordered += wire;
      if (i != 31 && rng() % 4)
        copies.push_back(wire);
      if (i != 31 && rng() % 3 == 0)
        copies.push_back(wire);
    }
    shuffle(copies.begin(), copies.end(), rng);
    Receiver prop(cp);
    for (auto &line : copies)
      prop.receive(line, "feed_a");
    prop.advertise(47);
    auto lost = prop;
    lost.finish(time, none);
    prop.finish(time, [&](I lo, I hi) {
      return vector<string>(all.begin() + lo - 16, all.begin() + hi - 15);
    });
    bool ok = prop.sequence() == sha(ordered) && lost.state() == "INCOMPLETE" &&
              prop.cp.cut == 47;
    for (int i = 0; i < 3; i++)
      ok = ok && prop.cp.pos.at({"FUND", string(1, 'A' + i)}) == ref[i];
    if (!ok) {
      ofstream f("regression-" + to_string(seed) + ".txt");
      for (auto &line : copies)
        f << line;
      throw runtime_error("seed " + to_string(seed));
    }
  }
  cout << "PASS seeds 1901..2000 recoverable and incomplete\n";
}
