#include "replay_writer.h"
#include "replay_writer_entities.h"

#include "bird.h"
#include "bomb.h"
#include "bullet.h"
#include "def.h"
#include "flock.h"
#include "frag.h"
#include "ox.h"
#include "player.h"
#include "smoke.h"
#include "sopwith.h"
#include "target.h"

#include <cstdio>
#include <sstream>
#include <string>

static const char* replay_object_kind_name(const Object* obj)
{
  if (dynamic_cast<const Frag*>(obj) != 0) {
    return "Frag";
  }
  if (dynamic_cast<const Smoke*>(obj) != 0) {
    return "Smoke";
  }
  if (dynamic_cast<const Bomb*>(obj) != 0) {
    return "Bomb";
  }
  if (dynamic_cast<const Bullet*>(obj) != 0) {
    return "Bullet";
  }
  if (dynamic_cast<const Bird*>(obj) != 0) {
    return "Bird";
  }
  if (dynamic_cast<const Flock*>(obj) != 0) {
    return "Flock";
  }
  if (dynamic_cast<const Ox*>(obj) != 0) {
    return "Ox";
  }
  const Target* tgt = dynamic_cast<const Target*>(obj);
  if (tgt != 0) {
    switch (tgt->type) {
      case Target::FLAG:
        return "Flag";
      case Target::CHIMNEY:
        return "Chimney";
      case Target::FUEL:
        return "Fuel";
      case Target::TANK:
        return "Tank";
    }
  }
  return "Unknown";
}

static void append_field(std::ostream& o, const char* key, int v)
{
  o << '|' << key << '=' << v;
}

static void append_common_fields(std::ostream& o, const Object& obj, bool with_hitcounter)
{
  append_field(o, "angle", obj.angle);
  append_field(o, "firing", obj.firing);
  if (with_hitcounter) {
    append_field(o, "hitcounter", obj.hitcounter);
  }
  append_field(o, "inverted", obj.inverted);
  append_field(o, "life", obj.life);
  append_field(o, "speed", obj.speed);
  append_field(o, "width", obj.width);
  append_field(o, "height", obj.height);
  append_field(o, "colour", obj.colour);
  append_field(o, "x_frac", obj.x.frac);
  append_field(o, "x_int", obj.x.integer);
  append_field(o, "y_frac", obj.y.frac);
  append_field(o, "y_int", obj.y.integer);
  append_field(o, "xv_frac", obj.xv.frac);
  append_field(o, "xv_int", obj.xv.integer);
  append_field(o, "yv_frac", obj.yv.frac);
  append_field(o, "yv_int", obj.yv.integer);
}

/* Not static: Plane declares it as a friend, because half of these fields are protected. */
void replay_append_plane_fields(std::ostream& o, const Plane& plane)
{
  append_field(o, "ammo", plane.ammo);
  append_field(o, "bombs", plane.bombs);
  append_field(o, "collided", plane.collided);
  append_field(o, "endcounter", plane.endcounter);
  append_field(o, "endstatus", plane.endstatus);
  append_field(o, "lives", plane.lives);
  append_field(o, "maxlives", plane.maxlives);
  append_field(o, "plane_state", plane.state);
  append_field(o, "score", plane.score);
  append_field(o, "athome", plane.athome);
  append_field(o, "goinghome", plane.goinghome);
  append_field(o, "accel", plane.accel);
  append_field(o, "flaps", plane.flaps);
  append_field(o, "bomb_delay", plane.bomb_delay);
  append_field(o, "collxv", plane.collxv);
  append_field(o, "collyv", plane.collyv);
}

static std::string replay_plane_row(const Plane& plane)
{
  const Playerplane* human = dynamic_cast<const Playerplane*>(&plane);
  std::ostringstream o;
  o << (human != 0 ? "PLAYER" : "ENEMY") << "|entity_id=" << plane.replay_entity_id;
  append_common_fields(o, plane, true);
  replay_append_plane_fields(o, plane);
  if (human != 0) {
    append_field(o, "keys", human->effectivekeys);
  }
  return o.str();
}

static std::string replay_object_row(const Object& obj)
{
  const Target* target = dynamic_cast<const Target*>(&obj);
  const Frag* frag = dynamic_cast<const Frag*>(&obj);
  const Ox* ox = dynamic_cast<const Ox*>(&obj);
  std::ostringstream o;
  o << "OBJECT|entity_id=" << obj.replay_entity_id << "|object_kind=" << replay_object_kind_name(&obj);
  append_common_fields(o, obj, target != 0 || frag != 0);
  if (target != 0) {
    append_field(o, "target_state", target->state);
  }
  if (frag != 0) {
    append_field(o, "fragment_type", frag->type);
  }
  if (ox != 0) {
    append_field(o, "ox_state", ox->state);
  }
  return o.str();
}

static void append_ground_line(int frame_index)
{
  std::string line;
  line.reserve(static_cast<std::size_t>(MAX_X) * 13u + 96u);
  char head[96];
  std::snprintf(head, sizeof head,
                "GROUND|frame_index=%d|ground_count=%d|ground_values=",
                frame_index,
                MAX_X);
  line.append(head);
  char num[16];
  for (int i = 0; i < MAX_X; ++i) {
    if (i > 0) {
      line.push_back(',');
    }
    std::snprintf(num, sizeof num, "%d", static_cast<int>(ground[i]));
    line.append(num);
  }
  replay_writer_emit_line(line);
}

static void append_frame_row(int frame_index)
{
  std::ostringstream o;
  o << "FRAME|frame_index=" << frame_index;
  append_field(o, "framecounter", framecounter);
  append_field(o, "randv", randv);
  append_field(o, "level", level);
  replay_writer_emit_line(o.str());
}

void replay_write_logical_frame_snapshot()
{
  if (!replay_writer_is_open()) {
    return;
  }

  /* framecounter cannot number the frames: it does not advance in the frame that ends a game. */
  static int frame_index = 0;
  ++frame_index;

  replay_write_frame_begin(frame_index);
  append_frame_row(frame_index);
  append_ground_line(frame_index);
  /* The game's own order: it decides updates and collisions. */
  for (std::list<Object*>::const_iterator it = objectlist.begin(); it != objectlist.end(); ++it) {
    const Plane* plane = dynamic_cast<const Plane*>(*it);
    replay_writer_emit_line(plane != 0 ? replay_plane_row(*plane) : replay_object_row(**it));
  }
  replay_write_frame_end(frame_index);
}
