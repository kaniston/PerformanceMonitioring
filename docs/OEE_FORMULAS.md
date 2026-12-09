# OEE formulas and calculation rules

All calculations live in `Services/OeeCalculator.cs`. Controllers, views and JavaScript
never compute OEE; they only format the values produced on the server.

## Definitions

| Symbol | Meaning | Unit |
|---|---|---|
| Planned production time | Scheduled time available for the machine in the shift | minutes |
| Operating time | Planned time minus recorded stoppage time | minutes |
| Downtime | Total recorded stoppage inside the shift | minutes |
| Ideal cycle time | Ideal seconds to produce one unit | seconds per unit |
| Total count | All units produced in the period | units |
| Good count | Units that passed quality checks | units |
| Rejected count | Total minus good | units |

## Core formulas

```text
Availability = Operating Time / Planned Production Time × 100
Performance  = (Ideal Cycle Time × Total Count) / Operating Time (seconds) × 100
Quality      = Good Count / Total Count × 100
OEE          = Availability × Performance × Quality / 10,000
```

The implementation converts operating minutes to seconds before the performance
division, so `ideal cycle time` (seconds/unit) and `operating time` use the same unit.
No formula is duplicated elsewhere in the codebase.

## Aggregate (multi-machine) calculation

Machines are aggregated from totals, never by averaging percentages:

```text
Availability = Σ operating minutes / Σ planned minutes × 100
Performance  = Σ (ideal seconds × total count) / Σ operating seconds × 100
Quality      = Σ good / Σ total × 100
OEE          = Availability × Performance × Quality / 10,000
```

This avoids Simpson's-paradox distortions when machines have different shift lengths or
volumes. `OeeCalculator.CalculateAggregate` rejects an empty machine list.

## Edge cases

| Case | Behaviour |
|---|---|
| Planned production time ≤ 0 | `ArgumentOutOfRangeException`; the initializer/validation rejects such data first |
| Operating time < 0 or > planned time | Rejected by validation and by the calculator |
| Operating time = 0 | Availability is 0 when planned time is 0; otherwise availability is computed, performance is 0 (division guarded), OEE is 0 |
| Total count = 0 | Quality is 0 (no output to judge), performance is 0 |
| Ideal cycle time ≤ 0 | Rejected by validation and by the calculator |
| Good > total, or negative counts | Rejected by `ProductionDataValidator` and the calculator |
| Good + rejected ≠ total | Rejected by `ProductionDataValidator` for entered records |
| Performance > 100% | **Capped at 100% and flagged**, never silently accepted (see below) |

## Performance above 100%

Reported output can imply a speed faster than the ideal cycle time, which is physically
impossible and normally indicates a wrong cycle time or an over-reported count.

- `OeeMetrics.WasPerformanceCapped` is set to `true`.
- `PerformancePercent` (and therefore OEE) is clamped to the physically valid maximum.
- The affected machine is logged as a data-quality warning at startup of the calculation.
- The dashboard and machine detail pages display a visible **Data quality flag** banner
  naming the issue and asking for the cycle time and counts to be reviewed.
- Aggregate metrics propagate the flag if any contributing machine was capped.

The raw pre-cap value is intentionally not shown in the UI to avoid publishing an invalid
performance figure; the banner is the investigation trigger.

## Rounding

Internal calculations keep full `double` precision. Rounding happens only at display
time (views, chart payloads and CSV formatting), not in the calculation pipeline.

## Downtime and operating-time assumptions

- **Entered records** carry their own `planned_production_time_minutes` and
  `operating_time_minutes`; downtime for OEE purposes is
  `planned − operating`. Recorded downtime events are used for loss classification.
- **Sample records** derive operating time as `planned − recorded downtime`.
- Downtime must fall inside the selected shift window; overnight shifts (Shift C) are
  handled explicitly.
- Overlapping downtime events for the same machine, date and shift are rejected, so
  recorded downtime is not double-counted inside one slice.
- Loss analysis keeps **recorded** minutes (downtime events) separate from **estimated**
  minutes (performance gap and rejected-unit time) and labels each row accordingly.

## Target comparison

`TargetComparisonBuilder` compares calculated values with the demonstration targets from
configuration or the session target store, and reports absolute difference and
achievement percentage. Targets are demonstration values only; they are not official
company standards.
