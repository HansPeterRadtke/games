#pragma once
#include <cstdint>
#include "../../core/game_core_c.h"

// Unreal owns presentation only. Authoritative simulation state stays in game_core.
struct FGameCoreAdapter {
    void ApplyStateDelta(const GameCorePlayerState& state);
    void ApplyGameEvent();
};
