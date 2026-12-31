#include "replay_compare.h"

#include <fstream>
#include <sstream>
#include <utility>
#include <vector>

namespace {

typedef std::vector<std::pair<std::string, std::string> > Fields;

/** One line of a state dump: `KIND|key=value|key=value|...` */
struct Row {
  std::string kind;
  Fields fields;

  std::string get(const std::string& key) const
  {
    for (std::size_t i = 0; i < fields.size(); ++i) {
      if (fields[i].first == key) {
        return fields[i].second;
      }
    }
    return "";
  }

  bool has(const std::string& key) const
  {
    for (std::size_t i = 0; i < fields.size(); ++i) {
      if (fields[i].first == key) {
        return true;
      }
    }
    return false;
  }

  /** What identifies the row inside its frame, e.g. "OBJECT 45". */
  std::string identity() const
  {
    const std::string id = get("entity_id");
    return id.empty() ? kind : kind + " " + id;
  }

  std::string describe() const
  {
    const std::string object_kind = get("object_kind");
    return object_kind.empty() ? identity() : identity() + " (" + object_kind + ")";
  }
};

std::vector<std::string> split(const std::string& text, char separator)
{
  std::vector<std::string> parts;
  std::string::size_type start = 0;
  for (;;) {
    const std::string::size_type end = text.find(separator, start);
    if (end == std::string::npos) {
      parts.push_back(text.substr(start));
      return parts;
    }
    parts.push_back(text.substr(start, end - start));
    start = end + 1;
  }
}

Row parse_row(const std::string& line)
{
  const std::vector<std::string> parts = split(line, '|');
  Row row;
  row.kind = parts[0];
  for (std::size_t i = 1; i < parts.size(); ++i) {
    const std::string::size_type eq = parts[i].find('=');
    if (eq == std::string::npos) {
      row.fields.push_back(std::make_pair(parts[i], std::string()));
    }
    else {
      row.fields.push_back(std::make_pair(parts[i].substr(0, eq), parts[i].substr(eq + 1)));
    }
  }
  return row;
}

bool starts_with(const std::string& text, const char* prefix)
{
  return text.compare(0, std::string(prefix).size(), prefix) == 0;
}

/** True if a row with this identity follows `line` in the same frame. Reads the file up to there. */
bool rest_of_frame_has(std::ifstream& file, std::string line, const std::string& identity)
{
  while (!starts_with(line, "FRAME_END") && std::getline(file, line)) {
    if (parse_row(line).identity() == identity) {
      return true;
    }
  }
  return false;
}

void add_difference(std::vector<std::string>& differences,
                    const std::string& field, const std::string& left, const std::string& right)
{
  differences.push_back("field " + field + ": left " + left + ", right " + right);
}

/** The ground is one long list, so name the column instead of printing all of it. */
void compare_ground(const std::string& left, const std::string& right, std::vector<std::string>& differences)
{
  const std::vector<std::string> l = split(left, ',');
  const std::vector<std::string> r = split(right, ',');
  for (std::size_t x = 0; x < l.size() || x < r.size(); ++x) {
    const std::string lv = x < l.size() ? l[x] : "missing";
    const std::string rv = x < r.size() ? r[x] : "missing";
    if (lv != rv) {
      std::ostringstream field;
      field << "ground[" << x << "]";
      add_difference(differences, field.str(), lv, rv);
    }
  }
}

std::vector<std::string> differing_fields(const Row& left, const Row& right)
{
  std::vector<std::string> differences;
  for (std::size_t i = 0; i < left.fields.size(); ++i) {
    const std::string& key = left.fields[i].first;
    const std::string& value = left.fields[i].second;
    if (!right.has(key)) {
      add_difference(differences, key, value, "missing");
    }
    else if (right.get(key) != value) {
      if (key == "ground_values") {
        compare_ground(value, right.get(key), differences);
      }
      else {
        add_difference(differences, key, value, right.get(key));
      }
    }
  }
  for (std::size_t i = 0; i < right.fields.size(); ++i) {
    if (!left.has(right.fields[i].first)) {
      add_difference(differences, right.fields[i].first, "missing", right.fields[i].second);
    }
  }
  return differences;
}

ReplayCompareResult make_result(ReplayCompareStatus status, const std::string& message)
{
  ReplayCompareResult result;
  result.status = status;
  result.message = message;
  return result;
}

ReplayCompareResult different(const std::string& where, const std::string& what)
{
  return make_result(REPLAY_COMPARE_DIFFERENT, "first difference: " + where + ", " + what);
}

} // namespace

ReplayCompareResult replay_compare_files(const std::string& left_path, const std::string& right_path)
{
  std::ifstream left(left_path.c_str());
  std::ifstream right(right_path.c_str());
  if (!left.good()) {
    return make_result(REPLAY_COMPARE_ERROR, "could not open " + left_path);
  }
  if (!right.good()) {
    return make_result(REPLAY_COMPARE_ERROR, "could not open " + right_path);
  }

  std::string where = "before the first frame";
  std::string left_line;
  std::string right_line;
  for (int line = 1;; ++line) {
    const bool have_left = static_cast<bool>(std::getline(left, left_line));
    const bool have_right = static_cast<bool>(std::getline(right, right_line));
    if (!have_left && !have_right) {
      if (line == 1) {
        return make_result(REPLAY_COMPARE_ERROR, "both files are empty");
      }
      return make_result(REPLAY_COMPARE_SAME, "files are the same");
    }

    /* The frame number comes first, so that every difference inside the frame is reported with it. */
    const std::string& any_line = have_left ? left_line : right_line;
    if (starts_with(any_line, "FRAME_BEGIN|")) {
      where = "frame " + parse_row(any_line).get("frame_index");
    }

    if (!have_left || !have_right) {
      return different(where, std::string(have_left ? "right" : "left") + " file ends here, the other continues with " +
                              parse_row(any_line).describe());
    }
    if (left_line == right_line) {
      continue;
    }

    const Row left_row = parse_row(left_line);
    const Row right_row = parse_row(right_line);
    if (left_row.identity() == right_row.identity()) {
      const std::vector<std::string> differences = differing_fields(left_row, right_row);
      std::ostringstream what;
      what << left_row.describe();
      if (differences.empty()) {
        what << ", same fields in a different order";
      }
      const std::size_t shown = 8;
      for (std::size_t i = 0; i < differences.size() && i < shown; ++i) {
        what << (i == 0 ? ", " : "\n  also ") << differences[i];
      }
      if (differences.size() > shown) {
        what << "\n  and " << differences.size() - shown << " more";
      }
      return different(where, what.str());
    }

    /* Different objects at the same place of the list: missing, extra, or only a different order? */
    const bool left_is_later_in_right = rest_of_frame_has(right, right_line, left_row.identity());
    const bool right_is_later_in_left = rest_of_frame_has(left, left_line, right_row.identity());
    std::string what = "left has " + left_row.describe() + " where right has " + right_row.describe();
    if (left_is_later_in_right && right_is_later_in_left) {
      what += ": both have the two, in a different order";
    }
    else {
      if (!left_is_later_in_right) {
        what += "; " + left_row.identity() + " is missing in right";
      }
      if (!right_is_later_in_left) {
        what += "; " + right_row.identity() + " is missing in left";
      }
    }
    return different(where, what);
  }
}
