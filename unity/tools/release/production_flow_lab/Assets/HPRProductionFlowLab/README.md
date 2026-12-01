# HPR Production Flow Lab — private evaluation v0.1.0

Compare two serial production-line scenarios before building a visual scene.
Open **Tools > HPR > Production Flow Lab** and load the example. Adjust the
horizon and periodic input offer interval; choose the maximum number of
source offers. Each station has a positive integer service time, one to
eight identical parallel machines, and a finite waiting buffer. A buffer
of zero means there is no waiting space outside a machine. Compare a
variant by changing the selected station's cycle, machine count and buffer.

The line starts empty. Offers occur at ticks zero, interval, twice the interval,
etc., strictly before the horizon, up to the configured offer count. An offer
that cannot enter the first station is rejected (not retained in an invisible
source queue). A processed item remains on its current machine until the next
station accepts it. Transfers happen downstream first, FIFO by processing
completion and source identity. Processing takes at least one tick. Sink
completions exactly at the horizon are counted. The model never discards
admitted items. Completed lead times exclude unfinished work. Mean waiting,
busy/blocked/idle fractions and mean work in process are time-weighted; peak
waiting and work in process are sampled at event boundaries. A tick is your
chosen consistent time unit, not necessarily a second.

The comparison uses identical source offers and changes only the chosen
station. Choosing another station resets its variant parameters from that
station's current base settings, preventing accidental reuse of the previous
station's parameters. Use **Reset variant from base** to discard manual variant
changes. Any input edit clears old results; run the comparison again. Use **Rank single-machine upgrades** to try adding exactly one
identical machine at each eligible station, separately. Up to twelve
scenarios are compared with the same base. The ranking prefers more
completed units, then fewer rejected offers, then less time-weighted work
in process; original station order breaks ties. Stations already at eight
machines are explicitly excluded. A zero or negative top output change is
not an improvement recommendation. Compare the unfinished inventory and
output changes before deciding; this model does not know machine cost,
selling price, demand uncertainty or profit. Copy the full ranking as JSON
if you need the exact scenario and counts outside the window. Copying raw counts, accumulated ticks and both scenario parameters as JSON requires an explicit button click; displayed rates can be recomputed from those fields. Inputs are
window-local; no scene, prefab, project settings or external service is
changed automatically. No assets or packages are installed. This tool is
not an industrial control, collision avoidance, safety certification,
real-time visual conveyor framework, stochastic simulator or prediction
of an actual factory's capacity. It has no transport delays, breakdowns,
rework, batches, competing product types or routing branches. Validate
the model assumptions independently before making real-world decisions.

Current revision is **private source-tested evaluation v0.1.0**. The
deterministic core and isolated synthetic window-interaction checks passed;
the exact source compiled against the installed Unity 2022.3.22f1 and
6000.6.8f1 managed Editor API assemblies without warnings. These are not
actual Unity import, native GUI or pipeline acceptance. No native-supported
Unity version, commercial license, public listing or sale is claimed.
Private evaluation only.
