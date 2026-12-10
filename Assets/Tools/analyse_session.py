#!/usr/bin/env python3
"""Summarise recorded trials using only Python's standard library.

These are detector-derived descriptive measurements, not an independent validation
of conducting ability. Aborted trials are excluded; intervals crossing invalid motion
or a frame gap > 150 ms are excluded instead of being mistaken for tempo errors.
"""
import argparse
import csv
import json
import math
from pathlib import Path
import statistics


def rows(path):
    with Path(path).open(newline='', encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))


def analyse(folder):
    folder = Path(folder)
    metadata = json.loads((folder / 'metadata.json').read_text())
    config = json.loads(metadata['configJson'])
    target = float(config['targetBpm'])
    if target <= 0:
        raise ValueError('targetBpm must be positive')
    events = rows(folder / 'events.csv')
    beats = rows(folder / 'beats.csv')
    motion = rows(folder / 'motion.csv')
    results = []
    for trial in sorted({e['trial'] for e in events if e['event'] == 'trial_start'}, key=int):
        trial_events = [e for e in events if e['trial'] == trial]
        completed = [e for e in trial_events if e['event'] == 'trial_complete']
        starts = [e for e in trial_events if e['event'] == 'measurement_start']
        if not completed or not starts or any(e['event'] == 'trial_aborted' for e in trial_events):
            continue
        start, end = float(starts[0]['realtime_s']), float(completed[-1]['realtime_s'])
        samples = sorted((m for m in motion if m['trial'] == trial
                          and start <= float(m['realtime_s']) <= end), key=lambda m: float(m['realtime_s']))
        timestamps = sorted(float(b['beat_time_s']) for b in beats
                            if b['trial'] == trial and start <= float(b['beat_time_s']) <= end)
        invalid_ranges = []
        for i, sample in enumerate(samples):
            t = float(sample['realtime_s'])
            if sample['tracked'] != '1' or sample['head_tracked'] != '1':
                invalid_ranges.append((t, t))
            if i and t - float(samples[i-1]['realtime_s']) > .15:
                invalid_ranges.append((float(samples[i-1]['realtime_s']), t))
        intervals, excluded = [], 0
        for a, b in zip(timestamps, timestamps[1:]):
            if b <= a or any(lo <= b and hi >= a for lo, hi in invalid_ranges):
                excluded += 1
            else:
                intervals.append(b-a)
        valid = sum(m['tracked'] == '1' and m['head_tracked'] == '1' for m in samples)
        mean = statistics.mean(intervals) if intervals else None
        sd = statistics.stdev(intervals) if len(intervals) >= 2 else None
        # No outlier trimming: detector misses/extra beats must remain visible for review.
        result = dict(participant=metadata['participantCode'], condition=metadata['condition'],
                      lesson=config['lesson'], trial=int(trial), phase=completed[-1]['phase'],
                      target_bpm=target, detected_beats=len(timestamps), valid_intervals=len(intervals),
                      excluded_intervals=excluded, motion_frames=len(samples),
                      tracked_frame_fraction=valid / len(samples) if samples else None,
                      mean_interval_bpm=60/mean if mean else None,
                      mean_abs_interval_bpm_error=statistics.mean(abs(60/x-target) for x in intervals) if intervals else None,
                      ibi_sd_ms=sd*1000 if sd is not None else None,
                      ibi_cv=sd/mean if sd is not None and mean else None,
                      simulation=metadata.get('desktopSimulation', False))
        results.append(result)
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('session', type=Path)
    parser.add_argument('--output', type=Path, help='Optional summary CSV; input recordings are not modified.')
    args = parser.parse_args()
    results = analyse(args.session)
    if args.output:
        if not results:
            raise SystemExit('No completed measured trials; no summary written.')
        with args.output.open('w', newline='', encoding='utf-8') as f:
            writer = csv.DictWriter(f, fieldnames=results[0].keys())
            writer.writeheader()
            writer.writerows(results)
    print(json.dumps(results, indent=2, allow_nan=False))


if __name__ == '__main__':
    main()
