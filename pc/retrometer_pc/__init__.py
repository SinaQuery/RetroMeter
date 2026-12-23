# RetroMeter. Creator: Sina Jahanbakhsh
"""RetroMeter PC side.

Layers (kept separate so a desktop app can reuse them):
  sensors.SensorHub   -> dict of metrics (no serial, no formatting)
  gpu                 -> GPU vendor auto-detect + NVIDIA / AMD backends
  lhm                 -> LibreHardwareMonitor reader (Windows temps, AMD GPU)
  display.FrameBuilder-> turns metrics into what the device shows (meters, LCD, LEDs)
  device.RetroMeterDevice -> USB serial link to the ESP32-C3
  cli                 -> command line loop that wires them together
"""
__version__ = "1.2"
