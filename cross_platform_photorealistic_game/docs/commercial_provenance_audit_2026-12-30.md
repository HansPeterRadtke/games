# Commercial provenance audit — 2026-12-30

Scope: the canonical `cross_platform_photorealistic_game` checkout at the current published `main` revision. This is an evidence audit of the repository and declared build chain, not a reconstruction of private historical provider accounts or a legal opinion.

## Repository result

The deterministic repository audit reports zero embedded payloads. No tracked `.blend`, `.glb`, `.gltf`, `.fbx`, `.obj`, `.usd`, `.usdz`, `.png`, `.jpg`, `.jpeg`, `.tif`, `.tiff`, `.exr`, `.hdr`, `.uasset`, audio payload, `.onnx`, `.pt`, `.safetensors`, or native library payload is present in the checked tree. The procedural workshop scene is generated from code and primitive Unity objects. The Unreal plugin declares `CanContainContent=false` and contains no packaged content.

This supports the narrow finding that no third-party model, texture, dataset, audio payload, pretrained weights, binary plugin, or marketplace asset is embedded in the checked repository. It does **not** prove that no such item exists in private host caches, historical build output, or previous authoring sessions.

## Exact external components and current published terms

Unity is a declared engine dependency. The repository has an explicit package manifest containing only Unity built-in modules: `com.unity.modules.physics`, `com.unity.modules.ui`, and `com.unity.modules.unitywebrequest`, each at `1.0.0`. There is no `packages-lock.json`, so resolved transitive package state cannot be certified from this checkout alone. Unity's current published Editor Software Terms allow distribution of the Unity Runtime as part of Projects subject to applicable fees and tier eligibility, and grant Unity 6 or earlier Projects distribution without a royalty, revenue share, or runtime fee. The current Unity 6 release page also states that the Runtime Fee is cancelled. This does not certify the installed host entitlement or any untracked package/content. Sources: https://unity.com/legal/editor-terms-of-service/software and https://unity.com/releases/unity-6.

Unreal Engine is a declared engine dependency for the adapter only. The plugin declares no content and only the engine modules `Core`, `CoreUObject`, and `Engine`. The repository does not vendor Unreal binaries. Epic's current Unreal licensing page states that game developers may use the engine with royalties after one million USD gross product revenue, with a standard five percent royalty on revenue above that threshold; the current UE 5.9 EULA update effective December 10, 2026 states that the standard royalty remains five percent, with a reduced three-point-five percent rate for qualifying Launch Everywhere with Epic releases. This is a commercial-engine licensing obligation, not a third-party asset license. Source: https://www.unrealengine.com/license and the December 10, 2026 EULA update.

Blender is referenced only as an external authoring/conversion tool by `assets/tools/blender_export_glb.py`; no Blender application, `.blend` source, mesh export, modified Blender distribution, or bundled add-on is present. The exporter deliberately writes `license.status=unknown`, so any future source asset is blocked until provenance is separately established. Blender's current official license page states Blender is GPL software and that artwork created with Blender is the creator's property and may be used commercially. If the project itself ever distributes a Blender Python add-on, Blender's published guidance states that such scripts must be GPL-compliant. Source: https://www.blender.org/about/license/.

CMake is used as the native build system and is not vendored. CMake is distributed under the OSI-approved BSD 3-Clause License. Source: https://cmake.org/licensing/.

Microsoft Visual Studio Build Tools / `cl.exe` are invoked by the Windows native build script. No compiler binaries are vendored. Microsoft's current download page states that Build Tools use requires a valid Visual Studio license except for the stated open-source-dependency exception. This is a build-host entitlement issue, not ownership of the resulting project source. Source: https://visualstudio.microsoft.com/downloads/.

## AI models, pretrained services, datasets and provider history

No model weights, provider SDK, inference call, dataset, or pretrained model file is present in the tracked game source. The repository therefore contains no evidence that a specific external AI model or protected dataset was embedded in the product. Repository evidence alone also cannot prove or disprove historical ChatGPT/OpenAI or local-model authoring assistance. Per the owner directive, no AI-free claim is made and no specific model/provider is attributed without authoring/provider records.

## Required commercial replacement action

No third-party model or texture replacement is currently indicated by repository evidence. The required action is therefore **none identified from the checked source tree**. Commercial distribution must remain gated until host-level generated-content inspection, Unity resolved-package state, installed engine/tool entitlement, and relevant historical authoring/provider records are verified. No paid third-party license should be purchased to solve an unproven dependency.

## Evidence limitations

The following remain unverified from this repository-only audit: private Nitro/ThinkStation caches and generated output, complete historical provider/job logs, actual installed Unity/Unreal/Blender versions and entitlements on the target hosts, and any target-host imported assets that were never committed to Git. The audit therefore establishes repository provenance, not final commercial clearance.
