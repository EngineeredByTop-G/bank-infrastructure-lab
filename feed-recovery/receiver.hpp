#pragma once
#include <algorithm>
#include <arpa/inet.h>
#include <array>
#include <charconv>
#include <chrono>
#include <climits>
#include <cstdint>
#include <deque>
#include <filesystem>
#include <fstream>
#include <functional>
#include <iostream>
#include <map>
#include <openssl/sha.h>
#include <optional>
#include <poll.h>
#include <random>
#include <set>
#include <sstream>
#include <stdexcept>
#include <string>
#include <thread>
#include <unistd.h>
#include <vector>
using namespace std;
using I = int64_t;
using Range = pair<I, I>;
using Positions = map<pair<string, string>, I>;
inline void check(bool ok, const string &why) {
  if (!ok)
    throw runtime_error(why);
}
inline string sha(const string &s) {
  unsigned char d[SHA256_DIGEST_LENGTH];
  SHA256(reinterpret_cast<const unsigned char *>(s.data()), s.size(), d);
  string result;
  for (unsigned char c : d) {
    result += "0123456789abcdef"[c >> 4];
    result += "0123456789abcdef"[c & 15];
  }
  return result;
}
inline vector<string> fields(string_view line) {
  check(!line.empty() && line.size() <= 1024 && line.back() == '\n',
        "SIZE_OR_LF");
  line.remove_suffix(1);
  vector<string> f;
  while (true) {
    size_t at = line.find(',');
    auto v = line.substr(0, at);
    check(v.size() >= 1 && v.size() <= 64 &&
              v.find_first_not_of("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefgh"
                                  "ijklmnopqrstuvwxyz_-") == string_view::npos,
          "BAD_TOKEN");
    f.emplace_back(v);
    if (at == line.npos)
      break;
    line.remove_prefix(at + 1);
  }
  return f;
}
inline I number(const string &s) {
  I value = 0;
  auto [end, ec] = from_chars(s.data(), s.data() + s.size(), value);
  check(ec == errc{} && end == s.data() + s.size() && value >= 0 &&
            to_string(value) == s,
        "BAD_INTEGER");
  return value;
}
struct Event {
  I seq, units;
  string stream, epoch, id, tx, asset, from, to;
  string wire() const {
    return "v1," + stream + "," + epoch + "," + to_string(seq) + "," + id +
           "," + tx + "," + asset + "," + from + "," + to + "," +
           to_string(units) + "\n";
  }
};
inline Event parse(string_view line) {
  auto f = fields(line);
  check(f.size() == 10 && f[0] == "v1", "SCHEMA");
  Event e{number(f[3]), number(f[9]), f[1], f[2], f[4], f[5], f[6], f[7], f[8]};
  check(e.from != e.to && e.units && e.seq, "BAD_TRANSFER");
  return e;
}
inline vector<string> lines(const string &path) {
  ifstream f(path, ios::binary);
  check(f.good(), path + " OPEN");
  vector<string> result;
  string s;
  char c;
  while (f.get(c)) {
    s += c;
    check(s.size() <= 1024,
          path + " line " + to_string(result.size() + 1) + " SIZE");
    if (c == '\n') {
      result.push_back(s);
      s.clear();
    }
  }
  check(s.empty() && !result.empty(), path + " LF");
  return result;
}
inline vector<Event> journal(string file = "fixtures/v1/committed.csv") {
  auto data = lines(file);
  check(data[0] == "stream_id,epoch,seq,event_id,instruction_id,asset,from_"
                   "account,to_account,units\n",
        "journal header");
  vector<Event> v;
  for (size_t i = 1; i < data.size(); ++i) {
    try {
      v.push_back(parse("v1," + data[i]));
    } catch (exception &x) {
      throw runtime_error(file + " line " + to_string(i + 1) + " " + x.what());
    }
  }
  return v;
}
struct Checkpoint {
  string stream, epoch;
  I cut = 0;
  Positions pos;
  explicit Checkpoint(string file = "fixtures/v1/opening.csv") {
    auto data = lines(file);
    check(data[0] == "stream_id,epoch,as_of_seq,asset,account,units\n" &&
              data.size() > 1,
          "checkpoint header");
    for (size_t i = 1; i < data.size(); i++) {
      auto f = fields(data[i]);
      check(f.size() == 6, "checkpoint fields");
      if (i == 1) {
        stream = f[0];
        epoch = f[1];
        cut = number(f[2]);
      }
      check(stream == f[0] && epoch == f[1] && cut == number(f[2]),
            "mixed checkpoint");
      check(pos.emplace(make_pair(f[3], f[4]), number(f[5])).second,
            "duplicate checkpoint");
    }
  }
};
struct Receiver {
  Checkpoint cp;
  size_t limit = 4096, byteLimit = 4096 * 1024, bytes = 0;
  map<I, Event> pending;
  map<I, string> history;
  map<string, I> ids, txs;
  vector<Event> released;
  optional<I> head;
  vector<Range> requests;
  string failure, original, competing;
  I highest, duplicates = 0, valid = 0, late = 0, attempts = 0;
  set<I> replayed;
  function<void(const Event &)> onRelease;
  explicit Receiver(const Checkpoint &c) : cp(c), highest(c.cut) {}
  void advertise(I h) {
    if (!failure.empty()) {
      if (h >= highest && (!head || h >= *head))
        head = h;
      return;
    }
    if (h < highest || (head && h < *head))
      failure = "HEAD_REGRESSION";
    else
      head = h;
  }
  vector<Range> gaps() const {
    vector<Range> out;
    I prev = cp.cut;
    for (auto &[n, e] : pending) {
      if (n - prev > 1)
        out.emplace_back(prev + 1, n - 1);
      prev = n;
    }
    auto end = max(highest, head.value_or(0));
    if (prev < end)
      out.emplace_back(prev + 1, end);
    return out;
  }
  string state() const {
    if (failure == "CONFLICT")
      return failure;
    if (!failure.empty())
      return "INCOMPLETE";
    if (!gaps().empty())
      return "GAPPED";
    if (!head)
      return "SYNCING";
    return "CURRENT_THROUGH(" + to_string(cp.cut) + ")";
  }
  void receive(string_view wire, string source) {
    if (!failure.empty())
      return;
    ++attempts;
    try {
      auto e = parse(wire);
      check(e.stream == cp.stream && e.epoch == cp.epoch, "WRONG_EPOCH");
      string digest = sha(e.wire());
      auto conflict = [&](I seq) {
        failure = "CONFLICT";
        original = history.at(seq);
        competing = digest;
      };
      ++valid;
      if (history.contains(e.seq)) {
        if (history.at(e.seq) != digest)
          conflict(e.seq);
        else {
          ++duplicates;
          if (replayed.contains(e.seq) && source != "replay")
            ++late;
        }
        return;
      }
      if (ids.contains(e.id)) {
        conflict(ids.at(e.id));
        return;
      }
      if (txs.contains(e.tx)) {
        conflict(txs.at(e.tx));
        return;
      }
      check(e.seq > cp.cut, "CHECKPOINT_REQUIRED");
      check(!head || e.seq <= *head, "HEAD_BEHIND");
      highest = max(e.seq, highest);
      check(history.size() < 65536, "HISTORY_LIMIT");
      if (e.seq - cp.cut > 1) {
        check(pending.size() < limit, "RECORD_LIMIT");
        check(bytes + wire.size() <= byteLimit, "BYTE_LIMIT");
      }
      if (source == "replay")
        replayed.insert(e.seq);
      history[e.seq] = digest;
      ids[e.id] = e.seq;
      txs[e.tx] = e.seq;
      pending.emplace(e.seq, e);
      bytes += wire.size();
      while (!pending.empty() && pending.begin()->first - cp.cut == 1) {
        auto &next = pending.begin()->second;
        auto a = cp.pos.find({next.asset, next.from}),
             b = cp.pos.find({next.asset, next.to});
        check(a != cp.pos.end() && b != cp.pos.end() &&
                  a->second >= next.units &&
                  b->second <= INT64_MAX - next.units,
              "BALANCE");
        a->second -= next.units;
        b->second += next.units;
        cp.cut = next.seq;
        released.push_back(next);
        bytes -= next.wire().size();
        if (onRelease)
          onRelease(next);
        pending.erase(pending.begin());
      }
    } catch (const exception &x) {
      failure = source + " record " + to_string(attempts) + " " + x.what();
    }
  }
  // Each callback returns an owning copy. Recompute holes after every attempt.
  template <class Clock, class Replay> void finish(Clock &clock, Replay fetch) {
    I start = clock.now();
    for (int i = 0; i < 2 && failure.empty() && !gaps().empty(); i++) {
      clock.wait(5);
      for (auto [lo, hi] : gaps()) {
        if (clock.now() - start >= 100) {
          failure = "DEADLINE";
          return;
        }
        requests.emplace_back(lo, hi);
        auto batch = fetch(lo, hi);
        if (clock.now() - start >= 100) {
          failure = "DEADLINE";
          return;
        }
        for (auto &line : batch) {
          if (!failure.empty())
            return;
          try {
            auto item = parse(line);
            check(item.seq >= lo && item.seq <= hi, "OUTSIDE_REQUEST");
          } catch (const exception &x) {
            failure =
                "replay record " + to_string(attempts + 1) + " " + x.what();
            return;
          }
          receive(line, "replay");
        }
        if (!failure.empty())
          return;
      }
    }
    if (failure.empty() && !gaps().empty())
      failure = "REPLAY_EXHAUSTED";
    if (failure.empty() && !head)
      failure = "HEAD_UNKNOWN";
  }
  string sequence() const {
    string s;
    for (auto &e : released)
      s += e.wire();
    return sha(s);
  }
};
struct Virtual {
  I t = 0;
  I now() { return t; }
  void wait(I ms) { t += ms; }
};
struct Real {
  I now() {
    return chrono::duration_cast<chrono::milliseconds>(
               chrono::steady_clock::now().time_since_epoch())
        .count();
  }
  void wait(I ms) { this_thread::sleep_for(chrono::milliseconds(ms)); }
};
struct Leg {
  int fd = socket(AF_INET, SOCK_DGRAM | SOCK_CLOEXEC, 0);
  sockaddr_in addr{};
  Leg() {
    addr.sin_family = AF_INET;
    addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
    check(fd >= 0 && bind(fd, (sockaddr *)&addr, sizeof(addr)) == 0, "bind");
    socklen_t len = sizeof(addr);
    check(getsockname(fd, (sockaddr *)&addr, &len) == 0, "getsockname");
  }
  Leg(const Leg &) = delete;
  ~Leg() { close(fd); }
  void send(const string &s) {
    check(sendto(fd, s.data(), s.size(), 0, (sockaddr *)&addr, sizeof(addr)) ==
              ssize_t(s.size()),
          "send");
  }
  string read(int ms = 100) {
    pollfd p{fd, POLLIN, 0};
    if (poll(&p, 1, ms) <= 0)
      return {};
    char data[1025];
    auto n = recv(fd, data, sizeof data, MSG_TRUNC);
    check(n >= 0 && n <= 1024, "UDP_SIZE");
    return string(data, n);
  }
};
inline optional<I> percentile(vector<I> values, int p) {
  if (values.empty())
    return {};
  sort(values.begin(), values.end());
  return values.at((p * values.size() + 99) / 100 - 1);
}
int bench(string dir, bool summary);
