#ifndef SOPWITH_REPLAY_COMPARE_H
#define SOPWITH_REPLAY_COMPARE_H

#include <string>

enum ReplayCompareStatus {
  REPLAY_COMPARE_SAME = 0,
  REPLAY_COMPARE_DIFFERENT = 1,
  REPLAY_COMPARE_ERROR = 2
};

struct ReplayCompareResult {
  ReplayCompareStatus status;
  std::string message; /* First difference: frame, object and field. */
};

ReplayCompareResult replay_compare_files(const std::string& left_path, const std::string& right_path);

#endif /* SOPWITH_REPLAY_COMPARE_H */
