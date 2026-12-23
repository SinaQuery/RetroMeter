# RetroMeter PC script

**Creator:** Sina Jahanbakhsh

This Python script reads the PC's values and sends them to the board. On Windows the [app](../app/README.md) replaces it.
Use the script on Linux, or if you prefer it. Only one of them can use the board at a time.

```
pip install -r requirements.txt
python retrometer.py --list      # detected GPU, all sensors and an LCD preview
python retrometer.py             # finds the board and starts sending
python retrometer.py --dry-run   # no board: prints what it would send
```

Settings are in `retrometer_pc/config.py`.

## Where the values come from

| | Windows | Linux |
|---|---|---|
| CPU temperature and power | LibreHardwareMonitor | Kernel (power needs the fix below) |
| NVMe temperature | LibreHardwareMonitor | Kernel |
| NVIDIA GPU | NVIDIA's driver library | NVIDIA's driver library |
| AMD GPU | LibreHardwareMonitor | amdgpu driver |
| Intel GPU | LibreHardwareMonitor | Not available, the meter stays at 0 |

If the PC has both an Intel GPU and an NVIDIA or AMD card, the card is used. Missing values show `--`.

**Windows:** install [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), run it as
administrator, and turn on Options > Remote Web Server (port 8085).

**Linux CPU power:** most distributions let only root read it. This allows it until the next restart:

```
sudo chmod o+r /sys/class/powercap/intel-rapl:0/energy_uj
```

## Files

| File | Job |
|---|---|
| `retrometer_pc/sensors.py` | Reads every value |
| `retrometer_pc/gpu.py` | Finds and reads the GPU |
| `retrometer_pc/lhm.py` | Reads LibreHardwareMonitor (Windows) |
| `retrometer_pc/display.py` | Turns values into needles, LCD text and lights |
| `retrometer_pc/device.py` | USB link to the board |
| `retrometer_pc/config.py` | Settings |
| `retrometer_pc/cli.py` | Command line |
