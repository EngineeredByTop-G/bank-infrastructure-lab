#include "receiver.hpp"
#include "tests.hpp"
#include <fcntl.h>

void publish(const string &path, const vector<Event> &events) {
  ofstream out(path);
  for (auto &e : events)
    out << e.wire();
  out.close();
  check(out.good(), "journal write");
  int fd = open(path.c_str(), O_RDONLY);
  check(fd >= 0 && fsync(fd) == 0, "journal sync");
  close(fd);
}
void demo(string dir, string mode, string journalPath, string headFile,
          bool udp) {
  filesystem::create_directories(dir);
  dir += "/";
  const bool restart = mode == "restart";
  const bool blind = headFile == "-";
  check(!blind || mode == "pause" || mode == "no-head", "MISSING_HEAD");
  const auto source = restart ? journalPath : dir + "replay.log";
  vector<Event> j;
  if (!restart) {
    j = journal(journalPath);
    check(!j.empty(), "EMPTY_JOURNAL");
    check(!filesystem::exists(source), "EXISTING_REPLAY_LOG");
    publish(source, j);
  }
  Receiver r(Checkpoint{});
  if (mode == "overflow")
    r.limit = 1;
  optional<I> head;
  if (!blind) {
    auto header = lines(headFile);
    auto f = fields(header.at(0));
    check(header.size() == 1 && f.size() == 4 && f[0] == "v1" &&
              f[1] == r.cp.stream && f[2] == r.cp.epoch,
          "BAD_HEAD");
    head = number(f[3]);
  }
  ofstream trace(dir + "trace.csv"), replay(dir + "replay-requests.csv");
  trace << "ordinal,leg,seq,action,cursor,state,A,B,C,pending,bytes,duplicates,"
           "late,head,missing,elapsed_us\n";
  replay << "attempt,from,to,returned\n";
  ofstream released(dir + "release.csv");
  released << "seq,event,origin,trigger,cursor,A,B,C\n";
  map<I, string> origins;
  string trigger;
  auto start = chrono::steady_clock::now();
  auto amounts = [&]() {
    string values;
    for (const auto &[key, value] : r.cp.pos)
      values += "," + to_string(value);
    return values;
  };
  r.onRelease = [&](const Event &e) {
    released << e.seq << ',' << e.id << ',' << origins.at(e.seq) << ','
             << trigger << ',' << r.cp.cut << amounts() << '\n';
  };
  unique_ptr<Leg[]> sockets;
  if (udp)
    sockets = make_unique<Leg[]>(2);
  int order = 0, missing = 0, omitted = 0;
  auto log = [&](string leg, I seq, string action) {
    auto us = chrono::duration_cast<chrono::microseconds>(
                  chrono::steady_clock::now() - start)
                  .count();
    trace << ++order << ',' << leg << ',' << seq << ',' << action << ','
          << r.cp.cut << ',' << r.state() << amounts() << ','
          << r.pending.size() << ',' << r.bytes << ',' << r.duplicates << ','
          << r.late << ',' << (r.head ? to_string(*r.head) : "-") << ',';
    for (auto [lo, hi] : r.gaps())
      trace << lo << '-' << hi << ' ';
    trace << ',' << us << '\n';
  };
  auto deliver = [&](int leg, const Event &e, string action) {
    string name = leg ? "feed_b" : "feed_a", wire = e.wire();
    if (udp) {
      sockets[leg].send(wire);
      wire = sockets[leg].read();
      if (wire.empty()) {
        missing++;
        log(name, e.seq, "socket_missing");
        return;
      }
    }
    trigger = name;
    origins.try_emplace(e.seq, name);
    auto duplicates = r.duplicates;
    r.receive(wire, name);
    if (action == "received" && r.duplicates != duplicates)
      action = "duplicate";
    else if (action == "received" && r.pending.contains(e.seq))
      action = "buffered";
    log(name, e.seq, action);
  };
  auto omit = [&](int leg, I seq) {
    ++omitted;
    log(leg ? "feed_b" : "feed_a", seq, "publisher_omission");
  };
  if (mode == "reorder")
    swap(j.at(1), j.at(2));
  for (auto e : j) {
    if (!r.failure.empty())
      break;
    if (mode == "epoch" && e.seq == 16)
      e.epoch = "E2";
    if (mode == "swap" && e.seq == 19)
      e.to = "C";
    for (int leg = 0; leg < 2 && r.failure.empty(); leg++) {
      bool skip =
          (e.seq == 19 && set<string>{"file", "udp", "pause", "resume",
                                      "conflict", "unavailable", "interrupt"}
                              .contains(mode)) ||
          (mode == "middle" && (e.seq == 17 || e.seq == 18)) ||
          (mode == "single" && !leg && e.seq == 17) ||
          (mode == "overflow" && e.seq < 18) ||
          (mode == "race" && (leg || e.seq == 17));
      if (skip)
        omit(leg, e.seq);
      else
        deliver(leg, e, "received");
    }
  }
  if (head) {
    r.advertise(*head);
    log("control", *head, "manifest");
  } else {
    log("control", r.cp.cut, "manifest_unavailable");
  }
  auto fetch = [&](I lo, I hi) {
    vector<string> out;
    log("replay", lo, "request");
    if (mode == "race")
      deliver(0, j.at(1), "during_replay");
    trigger = "replay";
    if (mode != "unavailable")
      for (auto &wire : lines(source)) {
        auto e = parse(wire);
        if (e.seq >= lo && e.seq <= hi) {
          origins.try_emplace(e.seq, "replay");
          out.push_back(wire);
        }
      }
    replay << r.requests.size() << ',' << lo << ',' << hi << ',' << out.size()
           << '\n';
    if (mode == "interrupt") {
      // Stop after the replay read and before applying it. Nothing in memory
      // may be treated as a durable cursor by the next process.
      log("replay", lo, "interrupt_before_apply");
      replay.flush();
      trace.flush();
      released.flush();
      std::_Exit(74);
    }
    return out;
  };
  if (mode != "pause") {
    if (udp) {
      Real t;
      r.finish(t, fetch);
    } else {
      Virtual t;
      r.finish(t, fetch);
    }
    if (!r.requests.empty())
      log("replay", r.requests.back().first,
          r.failure.empty() ? "repaired" : "exhausted");
    if (r.failure.empty() && (mode == "file" || mode == "udp" ||
                              mode == "resume" || mode == "conflict")) {
      auto late = j.back();
      if (mode == "conflict")
        late.units++;
      deliver(1, late,
              mode == "conflict" ? "competing_copy" : "late_duplicate");
    }
    log("control", r.cp.cut, "finish");
  }
  ofstream ordered(dir + "ordered.csv");
  ordered << "stream_id,epoch,seq,event_id,instruction_id,asset,from_account,"
             "to_account,units\n";
  for (auto &e : r.released)
    ordered << e.wire().substr(3);
  ofstream result(dir + "gaps.json");
  result << "{\"state\":\"" << r.state() << "\",\"cursor\":" << r.cp.cut
         << ",\"head\":" << (head ? to_string(*head) : "null")
         << ",\"ranges\":[";
  int i = 0;
  for (auto [a, b] : r.gaps())
    result << (i++ ? "," : "") << "[" << a << "," << b << "]";
  result << "],\"original\":\"" << r.original << "\",\"competing\":\""
         << r.competing << "\",\"reason\":\"" << r.failure
         << "\",\"late\":" << r.late << ",\"copies\":" << r.valid
         << ",\"duplicates\":" << r.duplicates << ",\"omitted\":" << omitted
         << ",\"pending\":" << r.pending.size()
         << ",\"pending_bytes\":" << r.bytes
         << ",\"requests\":" << r.requests.size() << ",\"transport\":\""
         << (udp ? "udp" : "file") << "\"" << ",\"socket_missing\":" << missing
         << ",\"sequence_sha256\":\"" << r.sequence() << "\",\"positions\":[";
  i = 0;
  for (auto &[key, units] : r.cp.pos)
    result << (i++ ? "," : "") << units;
  result << "]}\n";
  for (auto out : {&result, &ordered, &trace, &replay, &released}) {
    out->close();
    check(out->good(), "OUTPUT_WRITE");
  }
  cout << mode << " " << r.state() << " cursor=" << r.cp.cut
       << " late=" << r.late << '\n';
}
int main(int argc, char **argv) {
  try {
    check(argc >= 2, "mode");
    string mode = argv[1];
    if (mode == "tests") {
      tests();
      return 0;
    }
    check(argc >= 3, "output directory");
    if (mode == "bench" || mode == "summarize")
      return bench(argv[2], mode == "summarize");
    check(argc == 5 || (argc == 6 && string(argv[5]) == "udp"),
          "mode dir journal head [udp]");
    check(set<string>{"file", "udp", "pause", "resume", "unavailable",
                      "conflict", "no-head", "interrupt", "restart", "healthy",
                      "reorder", "single", "middle", "overflow", "epoch",
                      "swap", "race"}
              .contains(mode),
          "UNKNOWN_MODE");
    demo(argv[2], mode, argv[3], argv[4], mode == "udp" || argc == 6);
    return 0;
  } catch (exception &x) {
    cerr << x.what() << '\n';
    return 1;
  }
}
