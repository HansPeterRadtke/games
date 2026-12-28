#pragma once

// Unreal adapter boundary: consume authoritative StateDelta/GameEvent data from the portable core.
// This layer owns Actor/Component presentation and input binding, never game truth.
struct FGameCoreAdapter {
    void ApplyStateDelta();
    void ApplyGameEvent();
};
