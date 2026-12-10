# HPR Production Flow Lab — private evaluation v0.1.3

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

## Save and reproduce a scenario

Choose **Copy current scenario** after entering a valid baseline and variant.
Save the copied plain text in your own text file or share it with a colleague.
It contains the complete line, ordered station names and capacities, arrival
schedule, horizon and the selected comparison station and variant parameters.
It does not contain a result, project asset, file path, credentials or code
to execute. Results are recalculated when the scenario is restored.

Copy the saved text to the clipboard and choose **Replace scenario from
clipboard**. The entire document is validated before asking you to confirm.
Confirmation replaces only the current window inputs and clears old results.
Cancellation or invalid input preserves the current study and results.
The tool reads the clipboard only when you request restoration, and writes
it only when you explicitly copy a scenario or result. No automatic file,
project settings, preferences or network storage is used. A copied scenario
is not automatically retained after closing the window: save the text yourself.

The version-one format begins with HPR_PRODUCTION_FLOW_SCENARIO_V1.
A tab-separated line record contains horizon, arrival interval, offer limit
and station count. Each ordered station record contains name, cycle, machine
count and waiting slots; the final variant record contains a zero-based
station index and its variant cycle, machine count and waiting slots. Names
use UTF-8 percent escaping for characters outside ASCII letters, digits,
hyphen, period, underscore and tilde. Numbers are nonnegative canonical
decimal integers. Standard LF and CRLF line endings are accepted. Prefer
copying the generated text rather than editing escapes manually. Unknown
versions, extra/missing records, invalid parameters, malformed Unicode and
oversized inputs are rejected rather than silently defaulted. Input length
is limited to 16,384 characters. The separate result JSON is not a scenario
and cannot be loaded with this action.

## Compare and rank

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

Version 0.1.2 reserves a wider field-label column for station inputs and
comparison results, including when docked. The minimum floating window size
is 560 by 360 editor units. Scroll vertically for long studies. Scenario text
format and simulation semantics are unchanged.

## Explore exact time intervals

Choose **Explore base / variant timeline** to open a separate snapshot of the
current scenario, with identical source demand and horizon for both alternatives.
Select a station, then choose a time interval. The paired colored strips show
the exact fraction of each station's available machine-time spent processing,
holding completed work because downstream capacity is unavailable (blocked),
or idle. Each interval's width is proportional to its actual duration.
The text gives the exact accumulated machine-ticks, mean waiting, line work in
process, source offers/rejections and sink completions. These are integrals of
the same event model, not approximations obtained by sampling at intervals.

By default the model divides the horizon into up to twenty-four nonempty
integer intervals (the API accepts one to sixty). Boundaries are the integer
floors of evenly spaced horizon fractions. Occupancy and source offers use
[start,end); sink completions use (start,end], including a completion exactly
at the horizon. This deliberate convention avoids losing or double counting
events. Idle is not a diagnosis of starvation, and a blocked period alone
does not identify the true throughput constraint.

The timeline is a snapshot, not a live view of later edits. Reopen it from
the main window after changing the scenario. **Copy complete timeline JSON**
copies all intervals, both full reports and the reproducible scenario text
only when requested. An Editor reload may discard the window; retain the
copied scenario if needed. No automatic files, scene objects, external
services, physical machine behavior or financial prediction.

Current revision is **private evaluation v0.1.3**. The
deterministic core and isolated synthetic window-interaction checks passed;
the exact source compiled against the installed Unity 2022.3.22f1 and
6000.6.8f1 managed Editor API assemblies without warnings. Exact native acceptance and screenshots are retained separately with each
release receipt; do not infer them from source compilation. No commercial
license, public listing or sale is claimed.
Private evaluation only.
