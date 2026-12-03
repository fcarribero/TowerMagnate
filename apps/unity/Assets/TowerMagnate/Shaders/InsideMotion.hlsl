#ifndef TOWER_INSIDE_MOTION_INCLUDED
#define TOWER_INSIDE_MOTION_INCLUDED

// Port of apps/web/src/render/insideMotion.ts, checked against Core/Plans/InsideMotion.cs by
// InsideMotionShaderTests. Each person loops over 4 waypoints in the unit, walking to one and
// staying a while before the next, from the person id and the animation clock alone.
//
// Floats cannot hold the routine: the clock is up to 2^22 ms and wraps around a cycle of a few
// seconds dozens of times, so a cycle a few microseconds off moves a person by a tenth of a
// millisecond. Times are kept exact instead, as 64-bit counts of 2^-32 ms in a uint2 (x the low
// word, y the high word): a pause is 1500 ms plus hash * 3500 / 2^32 ms, which is a whole number of
// those units, and a walk of q quarter columns takes q * 156.25 ms (1.6 columns a second). Waypoints
// are whole quarter columns, as the TypeScript rounds them, and are found with integer math too.

#define INSIDE_WAYPOINTS 4
#define INSIDE_MIN_PAUSE_MS 1500u
#define INSIDE_PAUSE_RANGE_MS 3500u
// A quarter column walked takes 625 * 2^30 units (156.25 ms).
#define INSIDE_QUARTER_WALK 625u

// The digits of a person id, for hashing "p" + id. Built once per vertex, so the hashes of a person
// do not divide the id again for every character. The digits are right-aligned: the last one is at
// index INSIDE_NAME_DIGITS - 1 and the first at index first, so every write has a fixed index.
#define INSIDE_NAME_DIGITS 10

struct InsideName
{
    uint chars[INSIDE_NAME_DIGITS];
    uint first;
};

InsideName InsideNameOf(uint id)
{
    InsideName name;
    uint value = id;
    uint first = INSIDE_NAME_DIGITS - 1u;
    [unroll] for (uint place = 0u; place < INSIDE_NAME_DIGITS; place++)
    {
        uint index = INSIDE_NAME_DIGITS - 1u - place;
        name.chars[index] = 48u + value % 10u;
        if (value > 0u) first = index;
        value /= 10u;
    }
    name.first = first;
    return name;
}

// hash() of insideMotion.ts over "p" + id with a salt, as the full 32-bit value (the TS divides it by 2^32).
uint InsideHash(InsideName name, uint salt)
{
    uint value = ((2166136261u ^ salt) ^ 112u) * 16777619u;
    for (uint index = name.first; index < INSIDE_NAME_DIGITS; index++)
    {
        value = (value ^ name.chars[index]) * 16777619u;
    }
    value ^= value >> 15;
    value *= 2246822519u;
    value ^= value >> 13;
    return value;
}

// The high 32 bits of a * b.
uint InsideMulHi(uint a, uint b)
{
    uint a0 = a & 0xFFFFu;
    uint a1 = a >> 16;
    uint b0 = b & 0xFFFFu;
    uint b1 = b >> 16;
    uint p00 = a0 * b0;
    uint p01 = a0 * b1;
    uint p10 = a1 * b0;
    uint middle = (p00 >> 16) + (p01 & 0xFFFFu) + (p10 & 0xFFFFu);
    return a1 * b1 + (p01 >> 16) + (p10 >> 16) + (middle >> 16);
}

uint2 InsideAdd(uint2 a, uint2 b)
{
    uint low = a.x + b.x;
    return uint2(low, a.y + b.y + (low < a.x ? 1u : 0u));
}

uint2 InsideSub(uint2 a, uint2 b)
{
    return uint2(a.x - b.x, a.y - b.y - (a.x < b.x ? 1u : 0u));
}

bool InsideLess(uint2 a, uint2 b)
{
    return a.y < b.y || (a.y == b.y && a.x < b.x);
}

// The low 64 bits of a * b.
uint2 InsideMul(uint2 a, uint b)
{
    return uint2(a.x * b, InsideMulHi(a.x, b) + a.y * b);
}

float InsideToFloat(uint2 a)
{
    return (float)a.y * 4294967296.0 + (float)a.x;
}

// Waypoint in quarter columns from the unit's first column: round(hash / 2^32 * room * 4),
// halves up, with room8 = room * 8 (under 2^12).
uint InsideQuarters(uint hash, uint room8)
{
    uint high = (hash >> 16) * room8;
    uint low = (hash & 0xFFFFu) * room8;
    return (high + (low >> 16) + 65536u) >> 17;
}

// A waypoint's pause: 1500 ms plus hash / 2^32 * 3500 ms, in 2^-32 ms.
uint2 InsidePause(uint hash)
{
    return InsideAdd(uint2(0u, INSIDE_MIN_PAUSE_MS), uint2(hash * INSIDE_PAUSE_RANGE_MS, InsideMulHi(hash, INSIDE_PAUSE_RANGE_MS)));
}

// The walk between two waypoints, in 2^-32 ms.
uint2 InsideWalk(uint here, uint next)
{
    uint units = (here > next ? here - next : next - here) * INSIDE_QUARTER_WALK;
    return uint2((units & 3u) << 30, units >> 2);
}

// x (the column of the person's left edge), facing left (0 or 1) and walking (0 or 1) of the person
// with that name inside the unit of width columns from column from, at timeMs (0 to 2^22) of the animation
// clock. personWidth is in columns, a multiple of 1/8.
float3 InsideLook(InsideName name, uint from, uint width, float timeMs, float personWidth)
{
    uint room8 = (uint)round(max((float)width - personWidth, 0.0) * 8.0);
    uint quarters[INSIDE_WAYPOINTS];
    uint2 pauses[INSIDE_WAYPOINTS];
    [unroll] for (uint index = 0u; index < INSIDE_WAYPOINTS; index++)
    {
        quarters[index] = InsideQuarters(InsideHash(name, index), room8);
        pauses[index] = InsidePause(InsideHash(name, 100u + index));
    }
    uint2 cycle = uint2(0u, 0u);
    [unroll] for (uint walkIndex = 0u; walkIndex < INSIDE_WAYPOINTS; walkIndex++)
    {
        cycle = InsideAdd(cycle, pauses[walkIndex]);
        cycle = InsideAdd(cycle, InsideWalk(quarters[walkIndex], quarters[(walkIndex + 1u) % INSIDE_WAYPOINTS]));
    }

    // The time in 2^-32 ms: whole milliseconds in the high word, the fraction in the low one.
    float time = max(timeMs, 0.0);
    float wholeMs = floor(time);
    uint2 now = uint2((uint)min((time - wholeMs) * 4294967296.0, 4294967040.0), (uint)wholeMs);

    // now modulo the cycle: the float quotient is at most one off, and is corrected exactly.
    uint laps = (uint)floor(time / (InsideToFloat(cycle) / 4294967296.0));
    uint2 passed = InsideMul(cycle, laps);
    if (InsideLess(now, passed))
    {
        passed = InsideSub(passed, cycle);
    }
    uint2 left = InsideSub(now, passed);
    if (!InsideLess(left, cycle)) left = InsideSub(left, cycle);

    // Each person starts at their own point of the cycle: hash / 2^32 * cycle.
    uint offsetHash = InsideHash(name, 200u);
    uint2 offset = InsideAdd(uint2(offsetHash * cycle.y, InsideMulHi(offsetHash, cycle.y)), uint2(InsideMulHi(offsetHash, cycle.x), 0u));
    left = InsideAdd(left, offset);
    if (!InsideLess(left, cycle)) left = InsideSub(left, cycle);

    [unroll] for (uint stop = 0u; stop < INSIDE_WAYPOINTS; stop++)
    {
        uint here = quarters[stop];
        uint next = quarters[(stop + 1u) % INSIDE_WAYPOINTS];
        if (InsideLess(left, pauses[stop]))
        {
            bool facesLeft = InsideHash(name, 300u + stop) < 0x80000000u;
            return float3((float)from + here * 0.25, facesLeft ? 1.0 : 0.0, 0.0);
        }
        left = InsideSub(left, pauses[stop]);
        uint2 walk = InsideWalk(here, next);
        if (InsideLess(left, walk))
        {
            float progress = InsideToFloat(left) / InsideToFloat(walk);
            float quarter = (float)here + ((float)next - (float)here) * progress;
            return float3((float)from + quarter * 0.25, next < here ? 1.0 : 0.0, 1.0);
        }
        left = InsideSub(left, walk);
    }
    return float3((float)from + quarters[0] * 0.25, 0.0, 0.0);
}

#endif
