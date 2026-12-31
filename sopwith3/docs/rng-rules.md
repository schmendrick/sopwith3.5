# Random number and integer rules

What a port has to reproduce exactly. The code is the authority: `src/object.cpp` (`createexplosion`), `src/sopwith.cpp` (`seed_from_replay_token`, `inithistory`), `src/s_fix.h`.

All game randomness comes from one signed 16-bit value, `randv`. Under the standard rules it never changes after the start of the game.

## Seed

- **Normal game:** the current time, cut to 16 bits.
- **Recording:** a hash of the normalized tape path. Keep any folder prefix, strip trailing `.tape` / `.rec` (any case, repeatedly) from the file name and append `.tape`. Then, over its bytes, starting at `2166136261` (unsigned 32-bit): `h = (h XOR byte) * 16777619`. The seed is `h & 0x7fff`, or `1` if that is `0`.
- **Playback:** the seed stored in the first two bytes of the tape (little endian), which replaces the hash.

## Explosions

An explosion creates several fragments, `i = 1, 1 + step, ...` up to 15. `x` and `y` are the integer parts of that fragment's start position: the object's position, plus the fragment's velocity, plus half the object's size. So they differ per fragment.

- **Standard rules (`version == 2`):** `randv` never changes. `r = x * y * randv * 7491` (signed 32-bit, wrapping), then `type = (low16(r * i) * 8) >> 16`, unsigned.
- **`-D` rules (`version == 7`):** `randv = to_int16(y * x * randv + 7491)`, or `to_int16(74917777)` if that is `0`. Then `type = (randv & 0x1c0) >> 6`.

`(randv & 7)` also picks the explosion speed under the `-D` rules, and `(randv & 1)` picks the troubled-plane tone.

## C# notes

- C++ `long` is 32 bits here, so it maps to `int`, not `long`.
- Use `unchecked`, with explicit casts to `short`, `ushort` and `uint` wherever C++ narrows.
- Positions are 16.16 fixed point: a signed integer part and an unsigned 16-bit fraction. Adding two such numbers cuts the integer part to 16 bits; adding a plain `int` does not.

`tools/run-rng-parity.ps1` compares a C++ and a C# version of the seed and `randv` arithmetic. Both are separate copies of these rules, not the game's own code.
