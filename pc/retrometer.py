#!/usr/bin/env python3
# RetroMeter. Creator: Sina Jahanbakhsh
"""RetroMeter PC sender. Settings live in retrometer_pc/config.py.

  pip install -r requirements.txt
  python retrometer.py               # auto-finds the board
  python retrometer.py --list        # detected GPU (NVIDIA/AMD), sensors and LCD preview
  python retrometer.py --dry-run     # no board: print what would be sent
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from retrometer_pc.cli import main

if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
