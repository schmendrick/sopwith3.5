/*
  Plays the real game and lets the game itself record the tape.

  Linked with all game objects except keyboard.o: this file takes the place of the keyboard. Once per frame the game
  asks for the pressed keys, and the bot answers after looking at the game state. It only reads that state, so the
  recorded tape gives the same game when the normal executable plays it.

  SOPWITH_BOT=<scenario>:<seeds>:<frames> selects what it does; see scripts/replay/generate-tapes.ps1. There can be
  several seeds, "3.1.4", one for every 128 frames. That is how a winning game was found: try seeds for the next 128
  frames, keep the best, go on.
*/
#include "keyboard.h"
#include "bomb.h"
#include "bullet.h"
#include "computer.h"
#include "ground.h"
#include "player.h"
#include "smoke.h"
#include "sopwith.h"
#include "target.h"

#include <algorithm>
#include <cstdlib>
#include <random>
#include <sstream>
#include <string>
#include <vector>

volatile bool breakf;
int keysprev;
volatile int keysnext;
volatile int keyspressed;

int inkey() { return 0; }
void flushkeybuf() {}
void initkeyboard() {}
void deinitkeyboard() {}

namespace {

enum { SAFE_HEIGHT = 40, CLIMB_ANGLE = 2, VERTICAL_ANGLE = 4, LOOKAHEAD = 16, HOME_X = 1270, SEGMENT = 128 };

/* A copy of the player's plane, for asking the game's own autopilot what it would do. */
struct Probe : Plane {
  Probe(const Plane& plane) : Plane(plane) { firing = false; flaps = 0; }
  int wanted_flaps() const { return flaps; }
  int throttle() const { return accel; }
};

std::string scenario;
int total_frames;
int frame;
std::vector<unsigned int> seeds;
std::mt19937 random_source;

int pick(int count)
{
  return static_cast<int>(random_source() % count);
}

int height_above_ground()
{
  return player->y.integer - ground[player->x.integer + PLANE_WIDTH / 2];
}

/* The keys that do what the game's autopilot would do on the way to this point. */
int steer(int x, int y, Object* target)
{
  static int autopilot_state;
  Probe probe(*player);
  const int throttle = probe.throttle();
  if (player->state == Plane::FLYING) {
    probe.hitcounter = autopilot_state;
  }
  probe.aim(x, y, target, false, (framecounter & 0x1f) < 16 ? 16 : 0);
  if (player->state == Plane::FLYING) {
    autopilot_state = probe.hitcounter;
  }

  int keys = 0;
  if (probe.wanted_flaps() > 0) keys |= KEY_CLIMB;
  if (probe.wanted_flaps() < 0) keys |= KEY_DESCEND;
  if (probe.throttle() > throttle) keys |= KEY_ACCEL;
  if (probe.throttle() < throttle) keys |= KEY_BRAKE;
  if (probe.inverted != player->inverted) keys |= KEY_FLIP;
  if (probe.firing) keys |= KEY_FIRE;
  return keys;
}

/* Turns the nose towards this angle, the short way round. */
int turn_to(int angle)
{
  const int difference = (angle - player->angle) & (ANGLES - 1);
  if (difference == 0) return 0;
  return ((difference < ANGLES / 2) != player->inverted) ? KEY_CLIMB : KEY_DESCEND;
}

bool taking_off()
{
  static bool airborne;
  if (player->athome) airborne = false;
  if (height_above_ground() > SAFE_HEIGHT) airborne = true;
  return !airborne;
}

int take_off()
{
  const int angle = player->inverted ? ANGLES / 2 - CLIMB_ANGLE : CLIMB_ANGLE;
  return KEY_ACCEL | (player->speed >= minspeed ? turn_to(angle) : 0);
}

Object* nearest_target(const Object* other_than = 0)
{
  Object* nearest = 0;
  for (std::list<Object*>::const_iterator i = objectlist.begin(); i != objectlist.end(); ++i) {
    const Target* target = dynamic_cast<const Target*>(*i);
    if (target != 0 && target != other_than && target->state == Target::INTACT && target->colour != player->colour &&
        (nearest == 0 || std::abs((*i)->x.integer - player->x.integer) < std::abs(nearest->x.integer - player->x.integer))) {
      nearest = *i;
    }
  }
  return nearest;
}

bool is_enemy(const Object* object)
{
  const Target* target = dynamic_cast<const Target*>(object);
  const Plane* plane = dynamic_cast<const Plane*>(object);
  return object->colour != player->colour &&
         ((target != 0 && target->state == Target::INTACT) || (plane != 0 && plane->active() && !plane->athome));
}

/* True if an enemy will be at this point in so many frames. */
bool enemy_at(int x, int y, int frames)
{
  for (std::list<Object*>::const_iterator i = objectlist.begin(); i != objectlist.end(); ++i) {
    const int left = (*i)->x.integer + (*i)->xv.integer * frames;
    const int top = (*i)->y.integer + (*i)->yv.integer * frames;
    if (is_enemy(*i) && x >= left && x < left + (*i)->width && y <= top && y > top - (*i)->height) {
      return true;
    }
  }
  return false;
}

/* Would a bullet fired now hit something? */
bool good_shot()
{
  S_fix x = player->x + PLANE_WIDTH / 2;
  S_fix y = player->y - PLANE_HEIGHT / 2;
  const int speed = player->speed + level + BULLETSPEED;
  for (int i = 1; i < BULLETLIFE; ++i) {
    x += s_cos(speed, player->angle);
    y += s_sin(speed, player->angle);
    if (x.integer < 0 || x.integer >= MAX_X || y.integer <= ground[x.integer]) return false;
    if (enemy_at(x.integer, y.integer, i)) return true;
  }
  return false;
}

/* Would a bomb dropped now hit something? Falls the way Bomb::adjustfall() does it. */
bool good_drop()
{
  int x = player->x.integer + BOMB_WIDTH;
  int y = player->y.integer - PLANE_HEIGHT;
  int xv = player->xv.integer;
  int yv = player->yv.integer;
  for (int i = 1; x >= 0 && x < MAX_X && y > ground[x]; ++i) {
    if (enemy_at(x, y, i)) return true;
    if (i % BOMBLIFE == 0) {
      if (yv < 0) xv += (xv < 0) - (xv > 0);
      if (yv > TERMINAL_VELOCITY) --yv;
    }
    x += xv;
    y += yv;
  }
  return false;
}

/* Would this plane hit this place in so many frames, if it goes on shooting straight ahead? */
bool in_line_of_fire(const Object& shooter, int left, int bottom, int frames)
{
  const int speed = shooter.speed + level + BULLETSPEED;
  for (int flight = 1; flight < BULLETLIFE && flight <= frames; ++flight) {
    const int x = shooter.x.integer + PLANE_WIDTH / 2 + shooter.xv.integer * (frames - flight) +
                  s_cos(speed * flight, shooter.angle).integer;
    const int y = shooter.y.integer - PLANE_HEIGHT / 2 + shooter.yv.integer * (frames - flight) +
                  s_sin(speed * flight, shooter.angle).integer;
    if (x >= left && x < left + PLANE_WIDTH && y >= bottom && y < bottom + PLANE_HEIGHT) return true;
  }
  return false;
}

/* How many frames until the plane hits something if it turns like this for a while and then flies straight on. */
int frames_until_hit(int turn, int turning_frames, int lookahead)
{
  S_fix x = player->x;
  S_fix y = player->y;
  int angle = player->angle;
  for (int i = 1; i <= lookahead; ++i) {
    if (i <= turning_frames) angle = (angle + (player->inverted ? -turn : turn)) & (ANGLES - 1);
    x += s_cos(player->speed, angle);
    y += s_sin(player->speed, angle);
    const int left = std::max(0, std::min(x.integer, MAX_X - PLANE_WIDTH));
    const int bottom = y.integer - PLANE_HEIGHT;
    if (y.integer >= MAX_Y - 2 || bottom <= *std::max_element(ground + left, ground + left + PLANE_WIDTH) + 2) return i;
    for (std::list<Object*>::const_iterator o = objectlist.begin(); o != objectlist.end(); ++o) {
      const Object& other = **o;
      const bool own = other.colour == player->colour;
      if (&other == player || (own && instanceof<Bullet>(other)) || instanceof<Smoke>(other)) continue;
      /* A bomb starts so close below the plane that the boxes overlap: only going down is dangerous. */
      const int margin = own && instanceof<Bomb>(other) ? -4 : 2;
      if (is_enemy(&other) && instanceof<Plane>(other) && in_line_of_fire(other, left, bottom, i)) return i;
      const int other_left = other.x.integer + other.xv.integer * i;
      const int other_top = other.y.integer + other.yv.integer * i;
      if (other_left <= left + PLANE_WIDTH + margin && other_left + other.width + margin >= left &&
          other_top + margin >= bottom && other_top - other.height <= y.integer + margin) {
        return i;
      }
    }
  }
  return lookahead + 1;
}

/* Keeps the keys if there is a safe way to go on after them, otherwise turns the way that stays clear longest. */
int avoid(int keys, int lookahead = LOOKAHEAD)
{
  if (!player->flying() || player->speed == 0) return keys;
  const int wanted = ((keys & KEY_CLIMB) != 0) - ((keys & KEY_DESCEND) != 0);
  const int turns[] = {wanted, 1, -1, 0};
  int best = wanted;
  int best_frames = 0;
  for (int i = 0; i < 4 && best_frames <= lookahead; ++i) {
    for (int turning = 1; turning < ANGLES && best_frames <= lookahead; ++turning) {
      const int frames = frames_until_hit(turns[i], turning, lookahead);
      if (frames > best_frames) {
        best_frames = frames;
        best = turns[i];
      }
    }
  }
  if (best == wanted) return keys;
  return (keys & ~(KEY_CLIMB | KEY_DESCEND | KEY_FLIP | KEY_BRAKE)) | (best > 0 ? KEY_CLIMB : best < 0 ? KEY_DESCEND : 0);
}

/* The one of the 16 directions in which a bullet gets closest to the middle of the target. */
int aim_at(const Object* target)
{
  const int dx = target->x.integer + target->width / 2 - (player->x.integer + PLANE_WIDTH / 2);
  const int dy = target->y.integer - target->height / 2 - (player->y.integer - PLANE_HEIGHT / 2);
  int best = 0;
  for (int angle = 1; angle < ANGLES; ++angle) {
    if (dx * s_cos(256, angle).integer + dy * s_sin(256, angle).integer >
        dx * s_cos(256, best).integer + dy * s_sin(256, best).integer) {
      best = angle;
    }
  }
  return best;
}

/* Flies above the target, points the nose at it when it is in range, shoots, and pulls up in time. */
int attack(const Object* target, int height)
{
  const int distance = std::abs(target->x.integer - player->x.integer);
  int keys;
  if (distance > 50 && distance < 140 && height_above_ground() > SAFE_HEIGHT) {
    keys = avoid(turn_to(aim_at(target)), LOOKAHEAD / 2);
  }
  else {
    /* The two targets on the mountains at the ends are too high to fly over. */
    keys = avoid(steer(target->x.integer, std::min(target->y.integer + height, static_cast<int>(CRUISEHEIGHT)), 0));
  }
  if (good_shot()) keys |= KEY_FIRE;
  return keys;
}

/* Destroys everything that belongs to the enemy, and goes home for fuel and ammunition. */
int win()
{
  static bool going_home;
  static int height;
  static bool bombing, second_nearest;
  if (frame % SEGMENT == 1) {
    height = 40 + pick(30);
    bombing = pick(2) == 0;
    second_nearest = pick(4) == 0;
  }
  if (player->ammo < 30 || player->life < MAX_FUEL / 4) going_home = true;
  if (player->athome && player->ammo == MAX_AMMO && player->life == MAX_FUEL) going_home = false;
  if (going_home) {
    if (player->athome) return 0;
    /* The game's own way home does not look out for anything, so use it only for the landing. */
    return std::abs(player->x.integer - HOME_X) < 120 ? KEY_GOHOME : avoid(steer(HOME_X, 140, 0));
  }
  if (taking_off()) return take_off() | (good_shot() ? KEY_FIRE : 0);
  const Object* target = nearest_target();
  if (target == 0) return 0;
  if (second_nearest && nearest_target(target) != 0) target = nearest_target(target);
  /* Only in level flight: otherwise the plane and its bomb meet again. */
  const int keys = attack(target, height);
  return keys | (bombing && player->yv.integer == 0 && (keys & KEY_DESCEND) == 0 && good_drop() ? KEY_BOMB : 0);
}

/* Stays close to enemy targets, so that they shoot, and hits them now and then. */
int targets()
{
  if (taking_off()) return take_off();
  const Object* target = nearest_target();
  if (target == 0) return 0;
  const int keys = attack(target, 50);
  return frame % 200 < 150 ? keys & ~KEY_FIRE : keys;
}

/* Full speed, then the brake: once in level flight, once in a climb until the plane stalls, and once on the runway. */
int brake()
{
  if (player->athome && frame < 12) return frame < 6 ? KEY_ACCEL : KEY_BRAKE;
  if (taking_off()) return take_off();
  const int phase = frame % 150;
  if (phase < 60) return avoid(steer(1700, 130, 0));
  if (phase < 75) return KEY_BRAKE | turn_to(0);
  if (phase < 100) return KEY_BRAKE | turn_to(VERTICAL_ANGLE);
  return avoid(steer(1300, 130, 0));
}

/* Flies into the ground until no plane is left. The game then starts again. */
int crash()
{
  static bool lost;
  if (player->endstatus != Plane::NOTFINISHED) lost = true;
  if (taking_off()) return take_off();
  return lost ? avoid(steer(1700, 130, 0)) : turn_to(3 * ANGLES / 4);
}

/* What novice mode does differently: no stalling at the ceiling or at low speed, endless bombs and bullets. */
int novice()
{
  if (taking_off()) return take_off();
  const int phase = frame % 240;
  if (phase < 70) return turn_to(VERTICAL_ANGLE) | KEY_ACCEL;
  if (phase < 110) return steer(1700, 120, 0) | KEY_BOMB;
  if (phase < 150) return turn_to(VERTICAL_ANGLE) | KEY_BRAKE;
  return steer(1300, 120, 0) | KEY_FIRE;
}

/* Random keys in between random destinations. Without the destinations every flight ends after a few seconds. */
int random_keys()
{
  static int until, keys, x, y;
  static bool steering;
  if (taking_off()) return take_off();
  if (frame >= until) {
    steering = pick(5) < 3;
    until = frame + (steering ? 20 + pick(50) : 1 + pick(10));
    x = 200 + pick(MAX_X - 400);
    y = originalground[x] + 10 + pick(120);
    static const int choice[] = {KEY_ACCEL, KEY_BRAKE, KEY_CLIMB, KEY_CLIMB, KEY_DESCEND, KEY_FLIP, KEY_FIRE, KEY_BOMB, KEY_GOHOME};
    const int choices = sizeof choice / sizeof *choice;
    keys = choice[pick(choices)] | choice[pick(choices)];
  }
  if (!steering) return keys;
  return avoid(steer(x, y, nearest_target())) | (pick(12) == 0 ? KEY_BOMB : 0) | (pick(12) == 0 ? KEY_FIRE : 0);
}

void read_settings()
{
  const char* text = std::getenv("SOPWITH_BOT");
  std::string setting = text != 0 ? text : "";
  std::replace(setting.begin(), setting.end(), ':', ' ');
  std::istringstream in(setting);
  std::string seed_list;
  if (!(in >> scenario >> seed_list >> total_frames)) {
    std::cerr << "SOPWITH_BOT must be <scenario>:<seeds>:<frames>\n";
    std::exit(2);
  }
  std::replace(seed_list.begin(), seed_list.end(), '.', ' ');
  std::istringstream seeds_in(seed_list);
  for (unsigned int seed; seeds_in >> seed;) seeds.push_back(seed);
}

int scenario_keys()
{
  if (scenario == "win") return win();
  if (scenario == "targets") return targets();
  if (scenario == "brake") return brake();
  if (scenario == "crash") return crash();
  if (scenario == "novice") return novice();
  if (scenario == "random") return random_keys();
  std::cerr << "unknown scenario: " << scenario << "\n";
  std::exit(2);
}

} // namespace

/* Called exactly once per frame, before the player's plane is updated. */
void pollkeyboard()
{
  static bool quit;
  if (scenario.empty()) read_settings();
  if (frame % SEGMENT == 0 && frame / SEGMENT < static_cast<int>(seeds.size())) {
    random_source.seed(seeds[frame / SEGMENT]);
  }
  ++frame;
  keyspressed = 0;
  keysnext = 0;
  /* The first frame after a restart has the same framecounter as the frame before it, so a tape cannot tell them apart. */
  static int previous_framecounter = -1;
  const bool restarted = framecounter == previous_framecounter;
  previous_framecounter = framecounter;
  if (restarted) return;
  /* The game ignores all keys while the plane has crashed and after the end of a game. */
  if (quit || !player->active() || player->endstatus != Plane::NOTFINISHED) {
    if (!quit && scenario == "crash" && player->endstatus != Plane::NOTFINISHED) scenario_keys();
    return;
  }
  if (frame >= total_frames) {
    quit = true;
    keysnext = KEY_BREAK;
    return;
  }
  keysnext = scenario_keys();
}
