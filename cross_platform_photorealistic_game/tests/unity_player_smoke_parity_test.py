from pathlib import Path

root = Path(__file__).resolve().parents[1]
source = (root / "engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs").read_text()
native = (root / "tests/c_api_world_slice_runner.cpp").read_text()
start = source.index("private IEnumerator RunPlayerSmoke()")
end = source.index("private IEnumerator CompleteSmokeAfterScreenshot", start)
smoke = source[start:end]

# The actual graphical player must exercise the same deterministic world path
# as the portable C ABI acceptance runner, not only a parallel throwaway world.
for fragment in (
    "tick < 720", "tick > 300 && tick < 480", "tick == 90 || tick == 330",
    "gamecore_move(world, 1, z, ++sequence)",
    "gamecore_jump(world, ++sequence)", "gamecore_step(world)",
):
    assert fragment in smoke, fragment
for fragment in (
    "tick<720", "tick>300 && tick<480", "tick==90 || tick==330",
):
    assert fragment in native, fragment

# Require the visible player and artifact to follow authoritative native state.
for fragment in (
    "var startX = startState.x", "var reachedX = reachedState.x",
    "reachedX < 3.0 || reachedX <= startX + 5.0",
    "playerVisual.position.x - reachedX", "gamecore_interact(world, 42) != 1",
    "artifactVisual.gameObject.activeSelf", "Save()", "Load()",
    "Post-save movement did not change state",
    "Player position and motion not restored from file",
    "Collected artifact not restored from file",
    "SnapCameraToPlayer()", "ScreenCapture.CaptureScreenshot(screenshot)",
):
    assert fragment in smoke, fragment

completion = source[end:source.index("private static GameObject Primitive", end)]
assert "WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1 screenshot=" in completion
assert "WORLD_SLICE_PLAYER_FAIL" in completion
print("UNITY_GRAPHICAL_SMOKE_PARITY_PASS")
