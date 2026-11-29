# HPR Warehouse Junction Reservations — private original Unity source candidate

This first-party Unity source module addresses a narrow warehouse simulation problem: calculate finite, deterministic **time-slot reservations** for robots using designer-supplied waypoints, directed lanes, and physical intersection zones. It is not a generic vehicle controller, does not require any mesh, and does not automatically move a GameObject. A game or digital-twin designer can inspect whether explicit, already-chosen routes can share a junction in a fixed priority ordering and whether waiting bays are needed.

PRIVATE EVALUATION ONLY. NOT PUBLISHED. NOT NATIVE UNITY-ACCEPTED. NOT BUYER-READY OR LICENSED FOR SALE. This component is not a physical safety system. The first-party source is tested in an isolated C# runner, but the new native Unity Editor inspector has not been run, opened or screenshot checked in an actual project. A prior native Unity workload was explicitly denied. This source-only work must never be represented as a native Play Mode, clean buyer import or physical mobile-robot safety test.

## Unity workflow once a genuine separately permitted native Editor import exists

The one original source package is under Assets/HPRWarehouseJunction. Core scheduling and authoring scripts are in Runtime; the Inspector is in Editor to avoid Player-only UnityEditor references. In a fresh test Unity project, add HPR > Warehouse Junction Schedule Source component to a GameObject and configure its three serialized collections.

Nodes have unique case-sensitive ASCII IDs and allowWait values. Directed Lanes have a from/to Node ID, one through twelve durationTicks, and an optional conflictZone ID. Vehicle route requests have unique vehicle IDs, start tick, priority zero through nine, and a list of Node IDs. Route edges must exactly match directed Lanes. The source intentionally does not calculate a graph path: a designer provides the route and uses the scheduler to validate reserved time slots. Horizon is an integer from one to one hundred twenty-eight ticks.

Crucial physical modeling: every pair of lanes that physically intersects within one shared region MUST have exactly the same nonempty conflictZone. Otherwise the algorithm has no information that they conflict. Both directions of a lane share a capacity-one undirected reservation key and therefore block head-on exchanges. All represented vehicles must be included in the batch; a one-node route represents a stationary vehicle occupying its parking location through the planning horizon. Robots are not assumed to be present before their requested start tick.

In the custom Inspector, click Evaluate explicit routes (read only). The status and a bounded list of route steps, departure/arrival ticks, and shared zone names are shown. A valid result remains available from the component LastReport and the public static HprWarehouseJunctionScheduler.Schedule method. The optional evaluateAtStart flag only calculates a report in memory; it does not move or drive a vehicle. Editing any serialized route, node or lane in the custom Inspector clears the previous successful result, preventing stale visual confirmation. External code modifying graph definitions must call InvalidateReport and re-evaluate before using LastReport. Calling the scheduler does not edit the scene, assets, transforms, colliders, scripts, Player settings or files and does not access the network.

Three possible statuses:

SCHEDULED_WITH_LIMITS: every supplied explicit route has a logical finite-horizon reservation in the chosen fixed priority order. This does NOT certify actual vehicle collision safety, physics or a real production robot path.

REVIEW_REQUIRED: at least one request could not be admitted under that bounded fixed-order search. This is NOT proof that no alternative set of routes, waiting bays, time horizon or ordering might work. The entire requested batch returns zero bookings.

INCOMPLETE: graph/vehicle input is malformed, out-of-range or the bounded search budget was exhausted. No safe conclusion, and no partial bookings, are returned.

## Original simple simulation source case

Nodes WEST, EAST, NORTH, SOUTH have allowWait set to true. WEST -> EAST takes two ticks and is in conflict zone JUNCTION. NORTH -> SOUTH takes one tick and uses the same JUNCTION conflict zone.

A zero-setup pure C# example of these exact definitions is available via the static HprWarehouseJunctionExamples.EvaluateCrossingExample method. It returns an in-memory report and does not create a GameObject, change an asset or run Unity Editor.

Two requests begin at tick zero. AMR_EAST has priority nine and route WEST/EAST. AMR_SOUTH has priority one and route NORTH/SOUTH. Planning horizon is eight ticks.

The deterministic source planner admits AMR_EAST at tick zero, reserves the junction during slots zero and one, and arrives at EAST at tick two. AMR_SOUTH then waits in NORTH, uses JUNCTION at tick two, and arrives at SOUTH at tick three. Both destinations remain booked through the horizon. Without identical conflict zones, the source cannot detect crossing geometry and does not claim either vehicle avoids a physical collision.

## Hard technical limits and safety boundaries

At most five hundred Nodes, sixteen hundred directed Lanes, twenty-four vehicle requests, thirty-two nodes per route, one hundred twenty-eight horizon ticks, transit duration one through twelve ticks, and twenty-five thousand explored departure candidates per vehicle. Names consist of one through seventy-two ASCII letters, digits, underscore, hyphen and period. Duplicate identifiers, missing or repeated directed edges, negative time or priority, unreachable requested route segments, invalid names and input count overflow make the result INCOMPLETE.

A parked final node is reserved until the horizon, and the model assumes vehicle arrivals at nodes are discrete ticks. This is a conservative finite logical reservation model, not geometric route optimization or kinematic integration. A driver must separately account for robot footprints, edge crossing geometry, lanes without explicitly marked shared zones, vehicle acceleration, tire slip, pedestrians, obstacles, dynamic traffic, traffic direction changes and emergency stops. The scheduler deliberately does not claim optimal throughput, fairness, guaranteed physical collision avoidance, IEC or ISO robot safety certification, networked fleet synchronization or guaranteed solution existence. Do not use it to control real machines.

## Developer source and real acceptance gates

The original package uses ordinary Unity C# source and standard managed libraries only, with no external image, model, commercial plugin, machine learning service, runtime telemetry, map library or paid dependencies. README, LICENSE and ThirdPartyNotices are included with unique Unity metadata GUIDs. Private QA under the sibling qa source directory is NOT part of the buyer Assets folder.

Before a genuine seller handoff for public release, a separately authorized native Unity author project must import the exact original asset GUIDs, open the real Inspector and interact with it, demonstrate a sample with genuine screen capture, verify assembly reload and Play Mode behavior on actual Unity 2022.3 and Unity 6000.6, export a genuine Unity package, and import it into a separate clean buyer project. Supported pipelines, physics and robot visuals cannot be inferred from the pure scheduling tests. The sole existing shared seller must independently review rights, accurate AI-assisted source disclosure, support cost, price, market demand and owner permission for external publication.
