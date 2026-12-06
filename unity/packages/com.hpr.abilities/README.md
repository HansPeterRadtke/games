# HPR Abilities

Data-driven active abilities with cooldowns, costs, unlock gating, and event publication.

## Audience
Use this package when you want:
- authored `AbilityData` and `AbilityEffectData` assets
- an ability runner that activates abilities by id or unlocked slot order
- event-driven ability usage that integrates with an external HUD or analytics layer

## Included
- `AbilityData`
- `AbilityEffectData`
- `AbilityRunnerComponent`
- `IAbilityResourcePool`
- `IAbilityLoadout`
- `AbilityUsedEvent`
- `AbilityEffectAppliedEvent`
- `AbilityStatusEvent`
- `AbilityStateChangedEvent`

## Unity version
- tested with Unity `6000.4` (`6000.4.0f1`)
- intended minimum Unity editor version: `6000.4`

## Dependencies
- `com.hpr.eventbus`
- `com.hpr.stats`
- `com.unity.ugui` (Unity UI; required for the included demo and its scene builder)

## Installation
1. Add `com.hpr.abilities`, `com.hpr.eventbus`, and `com.hpr.stats` to your project.
2. Reference `HPR.Abilities.Runtime` from dependent asmdefs.
3. Create `AbilityEffectData` and `AbilityData` assets.
4. Add `AbilityRunnerComponent` to an actor.
5. Bind an `IAbilityResourcePool` and an explicit `IEventBusSource`.

When embedding the repository source (including its test assemblies and those
of its dependencies), enable the installed Unity version's bundled Test
Framework first. A minimal project without it can fail to compile the included
NUnit sources. The private retail archive excludes those test sources.

## Quick start
```csharp
runner.ConfigureAbilities(new[] { repairPulse, shockPulse });
runner.SetUnlockedAbilityIds(new[] { repairPulse.Id, shockPulse.Id });
runner.BindRuntimeServices(eventBusSourceAdapter, abilityResourcePool);

runner.TryActivate(repairPulse.Id);
```

Give each distinct ability on a runner a unique, stable `Id`. A copy of an
ability asset made with Unity's ordinary Duplicate command keeps its original
ID until you edit the copy. The suite Integration Guide assigns fresh IDs to
its sample copies. If two definitions
share an ID, their HUD slots show `DUPLICATE ID` and neither can spend resources
or start a cooldown. Other slots keep their positions and work normally. After
editing the IDs on a live runner, call `RefreshRuntimeBindings()` or configure
the loadout again. Unlock the new ID if your game gates that ability.

When an ability runner has no resource provider assigned, it discovers a local
`IAbilityResourcePool` only if exactly one is present. Multiple pools never
silently select the first. The Integration Guide's installer persists the
chosen provider as an **explicit binding**. If that component is later removed,
the ability refuses to spend resources until you rebind it; it does not fall
back to the remaining pool. `BindRuntimeServices` with a live provider selects
a replacement explicitly. Runtime Inspector-authored bindings become explicit
on their next successful refresh. For an already authored player, use the
installer or explicitly bind the intended provider before removing any other
provider. A `null` provider does not silently clear the protective lock.

## API overview
- `ConfigureAbilities(...)` updates the authored ability catalog
- `SetUnlockedAbilityIds(...)` controls which abilities are available at runtime
- `TryActivate(...)` and `TryActivateBySlot(...)` trigger abilities and publish events
- `BuildEntries()` and `BuildHudSummary(...)` expose UI-friendly snapshots of runtime state

## Demo
- Scene: `Packages/com.hpr.abilities/Demo/AbilitiesDemo.unity`
- Builder: `HPR.AbilitiesDemoSceneBuilder.BuildDemoScene`
- Batch validator: `HPR.AbilitiesPackageValidator.ValidateInBatch`

### Demo keyboard compatibility

The demo uses legacy keyboard edges when the old Input Manager is active
(including Both). A separate demo-only assembly provides the three keyboard
controls in New-only projects with the optional official Input System
package installed. The gameplay runtime and required package dependencies
are unchanged. No project input setting is switched automatically, and
legacy-only projects do not need the optional package. When no supported
keyboard backend is available the readout explains that limitation. This is
a desktop keyboard demo, not a general input abstraction or device-support
guarantee. The native compatibility evidence is separate from retail approval.

## Validation
- Unity batch mode:
  - `Unity -batchmode -projectPath <your-project> -executeMethod HPR.AbilitiesPackageValidator.ValidateInBatch -quit`
- repository helper (used inside this repo):
  - `EXECUTE_METHOD=HPR.AbilitiesPackageValidator.ValidateInBatch unity/tools/packages/validate_local_packages.sh com.hpr.abilities`

## Extension points
- add new effect types through `AbilityEffectType` and `AbilityRunnerComponent`
- subscribe to ability events for UI, telemetry, quests, or combat logs
- implement `IAbilityResourcePool` on custom actors or wrappers around existing stat systems
- place `DamageableTargetProxy` on child colliders when area damage needs to resolve an `IDamageable` target on another object

## Limitations
- the included runner supports heal, stamina restore, and area-damage effects only
- ability targeting UI and input bindings belong in the consuming project

## Samples
- Import the package sample from Package Manager > Samples > Abilities Demo.
- Open the imported `AbilitiesDemo.unity` under `Assets/Samples/HPR Abilities/<version>/Abilities Demo`.
- Its scene, two ability definitions and two effect assets have distinct sample asset identities. Edit those local definitions and effects to customize this demo; the installed package supplies its runtime and demo scripts.
- The package's own demo assets remain unchanged. An older imported sample may still point into `Packages/com.hpr.abilities/Demo`. Preserve your edits before manually updating its references or reimporting into a separate project; installation does not migrate existing copies.

## Documentation
- `Documentation~/Overview.md` provides package-specific installation and integration notes.
- `Documentation~/Support.md` lists the support and issue-reporting path.

## Support
- issue tracker: https://github.com/HansPeterRadtke/games/issues
- when reporting a package issue, include the package name, Unity version, and the validator log if available.


## Definition validation and save-compatible limits

`AbilityData.TryValidateRuntimeSettings(out reason)` validates resource cost,
cooldown and all non-null built-in effects. `AbilityEffectData` exposes the same
validation entry point for effect parameters. Cost and effect amounts must be
finite and nonnegative. Cooldown is finite and between zero and
`AbilityData.MaximumCooldownSeconds` (86400 seconds, one day), matching the existing
snapshot format's limit. Area-damage radius is finite and nonnegative; the existing
minimum effective radius of 0.25 meters is retained. Forward offset may be negative
but must be finite. Unsupported effect types and a null effect list are rejected.

`TryActivate` checks these settings before calling `SpendAbilityCost`, changing
health or starting cooldown. Invalid settings return false with a status reason;
negative values are no longer silently made free/instant activations. This guards
definition errors, not arbitrary failures or mutations inside custom adapter callbacks.

Empty effect lists and optional null slots retain their existing runtime behavior
for event-only integrations. The selected-object Editor installer has its separate
existing requirement for at least one independently owned effect asset. Relative
snapshot cooldowns pause while the game is closed and resume on the new game clock;
they are not wall-clock/offline-expiry timers. Runtime definition validation does
not itself load a customer save or replace a game's own save schema.

The December 5 private clean embedded-package validation in Unity 6000.4.0f1
resolved Unity UI 2.0.0 without a direct project UI request. The native NUnit
run passed all 29 Abilities, four Eventbus and two Stats cases. The separate
demo validator regenerated and validated its own disposable scene while the
saved import/test project and original package source remained unchanged.
This validates the dependency correction in the current development source,
not a new retail archive, graphical acceptance or commercial approval.


## Editor regression tests

`Tests/EditMode/HPR.Abilities.Tests.EditMode.asmdef` contains 29 NUnit cases.
They cover unlocks, snapshot validation/restore, malformed definition rejection
before resource/effect callbacks, valid event-only optional slots, maximum saved
cooldown and valid zero-cost/zero-cooldown activation. The tests use public runner
APIs and callback counters; they do not depend on a particular Inspector layout.
Enable the installed Unity Editor's bundled Test Framework and run this assembly
in Edit mode. Tests in a UPM dependency may additionally need that package listed
in the consuming project's `testables` manifest entry. The private suite QA driver
stages the same tests into a disposable Assets test folder and records actual
native NUnit XML separately from archive-import/gameplay evidence.

The regression source is not added to the immutable private buyer archive. A native
NUnit result against an existing imported candidate does not certify a rebuilt UPM
package, visual usability, Player behavior or marketplace readiness.


## Resource provider lifetime

Activation rejects a missing or destroyed Unity resource-provider component before
calling its resource/effect methods or creating cooldown. The status explains that
the provider is missing or removed. Bind a live replacement through
`BindRuntimeServices` to resume use of the existing loadout/unlocks. Interface-held
managed references do not by themselves prove that a Unity component still exists.
This entry check does not make arbitrary customer callbacks transactional or guard
against a provider destroying itself partway through its own callback.
