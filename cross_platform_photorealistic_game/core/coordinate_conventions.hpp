#pragma once

namespace gamecore { namespace coords {
struct NeutralVec3 { double x=0, y=0, z=0; };

// Neutral interchange: meters, Y-up, Z-forward, right-handed.
// Unity presentation uses the same numeric position axes for this convention.
constexpr NeutralVec3 neutral_to_unity(NeutralVec3 v) { return v; }

// Unreal presentation: X/Y are ground-plane axes and Z is up.
constexpr NeutralVec3 neutral_to_unreal(NeutralVec3 v) { return {v.x, v.z, v.y}; }
constexpr NeutralVec3 unreal_to_neutral(NeutralVec3 v) { return {v.x, v.z, v.y}; }

// Movement commands use neutral X/Z ground-plane axes; Unreal input conversion
// therefore maps Unreal X/Y ground movement to neutral X/Z.
constexpr NeutralVec3 unreal_move_to_neutral(NeutralVec3 v) { return {v.x, 0.0, v.y}; }
} } // namespace gamecore::coords
