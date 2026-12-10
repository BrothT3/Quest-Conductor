"""Executable tests for the export/analysis contract; no Unity installation required."""
import csv
import json
from pathlib import Path
import tempfile
import unittest
from analyse_session import analyse


def write_csv(path, fields, data):
    with path.open('w', newline='') as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(data)


class AnalysisTests(unittest.TestCase):
    def fixture(self, folder, abort=False, lost=False, no_beats=False):
        folder = Path(folder)
        (folder/'metadata.json').write_text(json.dumps(dict(participantCode='P001', condition='Responsive',
            desktopSimulation=False, configJson=json.dumps(dict(targetBpm=90, lesson=0)))))
        events = [dict(trial=1, phase='PreTest', realtime_s=t, event=e) for t,e in
                  [(0,'trial_start'),(1,'measurement_start'),(5,'trial_aborted' if abort else 'trial_complete')]]
        write_csv(folder/'events.csv', ['trial','phase','realtime_s','event'], events)
        times = [] if no_beats else [1.1+i*2/3 for i in range(6)]
        write_csv(folder/'beats.csv', ['trial','beat_time_s'], [dict(trial=1,beat_time_s=t) for t in times])
        samples = [dict(trial=1,realtime_s=1+i*.01, tracked=0 if lost and i==50 else 1,head_tracked=1) for i in range(400)]
        write_csv(folder/'motion.csv', ['trial','realtime_s','tracked','head_tracked'], samples)

    def test_exact_tempo(self):
        with tempfile.TemporaryDirectory() as folder:
            self.fixture(folder)
            result = analyse(folder)[0]
            self.assertAlmostEqual(result['mean_interval_bpm'],90)
            self.assertAlmostEqual(result['mean_abs_interval_bpm_error'],0)
            self.assertAlmostEqual(result['ibi_sd_ms'],0)
            self.assertEqual(result['valid_intervals'],5)

    def test_aborted_is_excluded(self):
        with tempfile.TemporaryDirectory() as folder:
            self.fixture(folder,abort=True)
            self.assertEqual(analyse(folder),[])

    def test_tracking_loss_excludes_crossing_interval(self):
        with tempfile.TemporaryDirectory() as folder:
            self.fixture(folder,lost=True)
            result = analyse(folder)[0]
            self.assertEqual(result['valid_intervals'],4)
            self.assertEqual(result['excluded_intervals'],1)
            self.assertLess(result['tracked_frame_fraction'],1)

    def test_empty_beats_is_missing_not_zero_error(self):
        with tempfile.TemporaryDirectory() as folder:
            self.fixture(folder,no_beats=True)
            result = analyse(folder)[0]
            self.assertIsNone(result['mean_abs_interval_bpm_error'])
            self.assertEqual(result['detected_beats'],0)

    def test_frame_gap_excludes_crossing_interval(self):
        with tempfile.TemporaryDirectory() as folder:
            self.fixture(folder)
            path=Path(folder)/'motion.csv'
            with path.open() as f: data=list(csv.DictReader(f))
            data=[r for r in data if not 1.3<float(r['realtime_s'])<1.6]
            write_csv(path,list(data[0]),data)
            self.assertEqual(analyse(folder)[0]['excluded_intervals'],1)


if __name__ == '__main__':
    unittest.main()
