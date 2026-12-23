# RetroMeter hardware build guide

**Creator:** Sina Jahanbakhsh

Three analog meters, a 16x2 LCD, four backlight LEDs and a disk light show live PC values. One USB-C cable from the PC
carries both power and data. This guide describes the box as it was really built, including the changes made on the way
(section 11).

![The finished RetroMeter](images/front.jpg)

| Part | Shows |
|---|---|
| Left meter, DAC A | CPU load, 0 to 100 % |
| Middle meter, DAC C | GPU load, 0 to 100 % |
| Right meter, DAC B | RAM used, 0 to 100 % |
| LCD, switch in the centre | Temperatures |
| LCD, one side | Network |
| LCD, other side | Power and clocks |
| 4 backlight LEDs | One behind the logo, one in each meter |
| DISK light | Flickers with disk activity |
| PWR light | On whenever the box has USB power |

> **Mind the order.** The middle meter is DAC **C** and the right meter is DAC **B**.

Open these next to this guide:

- [`wiring.html`](wiring.html): the full schematic. Tap a wire colour to follow it. GitHub shows HTML files as code, so download it and open it in a browser.
- [`BOM.md`](BOM.md): parts list, or [`bom.html`](bom.html) with tick boxes.
- [`../enclosure/retrometer-box-drawings.pdf`](../enclosure/retrometer-box-drawings.pdf): box drawings at true scale.
- [`../meter-faces/`](../meter-faces/README.md): printable meter faces and labels.

## Contents

1. [Tools and parts](#1-tools-and-parts)
2. [Prepare the DAC boards](#2-prepare-the-dac-boards)
3. [Flash the board first](#3-flash-the-board-first)
4. [Power, level shifter and LCD](#4-power-level-shifter-and-lcd)
5. [DACs and meters](#5-dacs-and-meters)
6. [Backlight, disk light and page switch](#6-backlight-disk-light-and-page-switch)
7. [Calibrate the meters](#7-calibrate-the-meters)
8. [Make the box](#8-make-the-box)
9. [Final assembly](#9-final-assembly)
10. [Troubleshooting](#10-troubleshooting)
11. [Changes made during the build](#11-changes-made-during-the-build)
12. [Not measured or not confirmed](#12-not-measured-or-not-confirmed)

---

## 1. Tools and parts

Tools: soldering iron, multimeter, small screwdriver for the trimmers, wood saw, drill, glue, and a USB-C cable that
carries data (not charge-only).

Main parts:

- ESP32-C3 Super Mini
- 3 MCP4725 DAC boards (this build uses HW-315 clones)
- 3 VU meters, 500 µA full scale (coils measured 394 to 399 Ω)
- LCD1602 with an HW-61 (PCF8574) I2C backpack
- 4-channel BSS138 level shifter
- 2N2222 transistor, 6 LEDs, ON-OFF-ON mini toggle switch (MTS-103)
- 3 x 8.2 kΩ resistors and 3 x 2 kΩ multiturn trimmers

Resistors, capacitors, diodes and the fuse are in [`BOM.md`](BOM.md).

## 2. Prepare the DAC boards

Do this before any wiring. All three boards are the same type and can only use address 0x60 or 0x61, set by the ADDR
(A0) pin. The firmware uses that pin as a "which one answers" line:

| To write to | GPIO3 (DAC B A0) | GPIO0 (DAC C A0) | Address |
|---|---|---|---|
| DAC A | HIGH | HIGH | 0x60 |
| DAC B | HIGH | LOW | 0x61 |
| DAC C | LOW | HIGH | 0x61 |

1. **Mark the boards A, B and C.**
2. **DAC A:** connect ADDR to GND. Leave its own ADDR resistor in place.
3. **DAC B and DAC C:** ADDR must be free, so that only the select line drives it.
   - Cut the ADDR solder jumper, if the board has one.
   - **On HW-315 boards, also remove the 10 kΩ resistor from ADDR to GND.** If it stays, it works against the level
     shifter's 10 kΩ pull-up and the pin only reaches about 2.5 V. At 5 V the chip needs about 3.5 V for a sure "high".
   - Check: with the board unpowered, the multimeter shows no connection from ADDR to GND.
4. **I2C pull-ups:** every board has its own two pull-up resistors on SDA and SCL (often marked 472 or 103). Together
   they are too strong. Keep them on the LCD backpack and on one DAC, and remove them or cut their jumper on the other two.

## 3. Flash the board first

Do this while the board is still on its own, so any upload problem is easy to find.

1. Install [PlatformIO](https://platformio.org).
2. Plug in the ESP32-C3 and run this in `firmware/retrometer`:

   ```
   pio run -t upload
   ```

3. Open a serial monitor (`pio device monitor`), type `?` and press Enter. It answers `RETROMETER 1.6`.

Opening the port can restart the board, so wait about 3 seconds before the first command. All commands and the Arduino
IDE steps are in the [firmware README](../firmware/retrometer/README.md).

## 4. Power, level shifter and LCD

Everything runs from USB 5 V. There is no boost converter and no second supply.

```
PC USB ──► ESP32-C3 (USB-C)
             ├─ 5V pin ─[0.5 A PTC fuse]─► 5V rail: shifter HV, 3 DACs, LCD, 4 backlight LEDs, PWR LED
             │                             100 µF + 100 nF from the rail to GND, after the fuse
             ├─ 3V3 pin ─► shifter LV, page switch
             └─ GND ─► one common ground
```

| ESP32-C3 pin | Goes to |
|---|---|
| 5V | PTC fuse, then the 5V rail |
| 3V3 | Shifter LV, page switch |
| GND | Common ground |
| GPIO5 | Shifter LV1, HV1 = **SDA** for all DACs and the LCD |
| GPIO6 | Shifter LV2, HV2 = **SCL** for all DACs and the LCD |
| GPIO3 | Shifter LV3, HV3 = **DAC B ADDR** |
| GPIO0 | Shifter LV4, HV4 = **DAC C ADDR** |
| GPIO7 | 470 Ω, then the 2N2222 base |
| GPIO10 | 330 Ω, then the DISK LED |
| GPIO1 | Page switch |
| GPIO2, 8, 9 | Leave free (boot pins) |
| GPIO4 | Not used (see section 11) |

1. Wire the fuse, capacitors, level shifter and LCD. Leave the DACs off for now.
2. Before plugging in, check that 5V, 3V3 and GND are not connected to each other.
3. Plug in USB. The LCD shows "RetroMeter".
4. **If the LCD lights up but shows no text,** turn the small blue trimmer on the backpack until the letters appear.
   That is the contrast setting.

**Safety**

- Never connect a second 5 V supply while USB is plugged in. It can push current back into the PC.
- Keep the capacitor at 100 µF. A much larger one draws a big spike at plug-in and can make the USB port drop out.
- Never power the DACs from more than USB 5 V. Their absolute maximum is 5.5 V.
- Keep the I2C wires under about 30 cm.

Calculated current is about 150 mA in normal use and 250 mA at worst. A USB 2.0 port supplies 500 mA.

## 5. DACs and meters

For each meter:

```
DAC OUT ──[8.2 kΩ]──[2 kΩ trimmer]──► meter (+)     meter (−) ── GND
          1N4148 across the meter: stripe (cathode) to (+), other end to (−)
```

- **Trimmer:** use the **middle leg and one outer leg**. Leave the other outer leg empty, or join it to the middle one.
- **Never leave out the 8.2 kΩ resistor.** It keeps the meter safe when the trimmer is at zero.

1. **Find each meter's (+).** Touch it to a 1.5 V battery through a 4.7 kΩ resistor. The needle should move right, to
   about 60 %. If it pushes left, swap the wires. Mark (+).
2. **Add DAC A** without a meter. Send `R 1 2048` and measure about 2.5 V on OUT.
3. **Add DAC B and DAC C.** `R 2 2048` must change only B, and `R 3 2048` only C. If two outputs move together, go back
   to section 2.
4. **Connect the meters:** DAC A to CPU, DAC C to GPU, DAC B to RAM.

`R` holds a value for 30 seconds, then the meter goes back to normal.

## 6. Backlight, disk light and page switch

### Backlight: logo and 3 meters

```
5V ──┬─[100 Ω]─► logo LED ──────┐
     ├─[100 Ω]─► CPU meter LED ─┤
     ├─[100 Ω]─► GPU meter LED ─┼─ joined (−) wire ─► 2N2222 collector    emitter ─ GND
     └─[100 Ω]─► RAM meter LED ─┘
GPIO7 ─[470 Ω]─► base          10 kΩ from base to GND
```

- Give **each LED its own 100 Ω** resistor. Use 150 Ω for red or yellow LEDs.
- **The joined (−) wire goes only to the collector.** If it touches GND anywhere, the LEDs stay fully on.
- **Check the transistor's legs first.** Flat side toward you, legs down: PN2222A is E-B-C, but P2N2222A is C-B-E.
  With the red probe on the base, a multimeter in diode mode shows about 0.6 to 0.7 V to both other legs.
- Test: `F 255` turns the LEDs on and `F 0` turns them off.

All four LEDs share one wire, so they always change together.

### DISK light

GPIO10 to 330 Ω to LED (+), LED (−) to GND. Test: `D 1000` makes it flicker.

### PWR light

5V to **150 to 220 Ω** to LED (+), LED (−) to GND. It has no GPIO pin and stays on whenever the box has USB power. The page and
effect settings don't change it.

With a typical red LED (about 2 V), 150 Ω gives about 19 mA and 220 Ω about 13 mA. Most small LEDs are rated for 20 mA.

### Page switch

```
3V3 ─[10k]─┬─[10k]─ GND
           ├─[100 nF]─ GND
GPIO1 ─────┴─ switch middle pin       outer pins: one to GND, one to 3V3
```

1. Check that the switch is ON-OFF-ON: with the lever in the middle, the middle pin connects to neither outer pin.
2. Flip it with the serial monitor open. The board prints `PAGE 0` (centre, temperatures), `PAGE 1` (GND side, network)
   and `PAGE 2` (3V3 side, power and clocks).
3. If the two sides are the wrong way round, swap the two outer wires.

## 7. Calibrate the meters

Calibrate at **70 %, not 100 %**. On this build the CPU needle hits its end stop at about 92, so a full-scale
adjustment would be wrong. Do it on the PC you will use, because USB voltage differs a little between PCs. Close the
RetroMeter app first, since only one program can use the port.

1. Send `R 1 2867`. That is 70 % drive for the CPU meter, held for 30 seconds. Repeat it when it runs out.
2. Turn that meter's trimmer until the needle points exactly at **70**.
3. Do the same with `R 2 2867` (RAM) and `R 3 2867` (GPU).
4. Check a low point: `R 1 1229` should read about 30.
5. Send `T` to sweep all three needles.

If a trimmer runs out of range, adjust in software: `C 1 4000` changes meter 1's full-scale value, and `Z 1 20` lifts its
zero. Both are saved on the board.

## 8. Make the box

The drawings PDF has every size and prints at 1:1, so sheets 2 and 3 work as drilling templates. Print at "Actual size"
and check one measurement with a ruler.

| Part | Qty | Size (mm) |
|---|---|---|
| Front panel, plywood | 1 | 175 x 95 x 3 |
| Back panel, plywood | 1 | 175 x 80 x 3 |
| Top board, beech faced | 1 | 175 x 41.9 x 3, front edge bevelled (40 on top) |
| Bottom board, beech faced | 1 | 175 x 90 x 3, front edge bevelled |
| Side board, beech | 2 (mirrored) | 88.1 x 74 x 18, front cut to 58° |

The outside sizes were measured on the real box and can be off by 1 to 3 mm. The side boards are 18 mm thick so that they
can hold the screws.

**Front panel holes,** measured from the lower left corner, seen from the front:

| Hole | Centre across | Centre up | Size |
|---|---|---|---|
| CPU, GPU, RAM meters | 42 / 88.5 / 135 | 64.5 | 35 mm round |
| LCD | 60 | 23.8 | 71.4 x 24.4 |
| Toggle switch | 107.5 | 21.7 | 6.2 mm |
| 4 screws | 5.5 from each side | 10 and 85 | 3 mm |

These openings were worked out from photos, to about 1 mm. **Check them against your own meters and LCD before cutting.**

**Back panel,** seen from behind: the USB-C socket is 26.5 mm from the left edge and 17 mm up. Its hole is drawn as 11 mm,
which is an estimate, so measure your socket's thread before drilling.

1. Cut the boards. Glue the side boards between the top and bottom boards.
2. Drill 2 mm pilot holes, 9 mm deep, into the side boards for the 8 panel screws.
3. Cut the front and back panels, round the corners (4 mm radius) and paint them mustard.
4. Glue on the brass strip, the meter rings and the LCD trim.
5. Print [`retrometer-A4-faces-and-labels.pdf`](../meter-faces/retrometer-A4-faces-and-labels.pdf) at 100 %. Fit the new
   meter faces, and glue the logo, DISK and PWR labels onto their wooden blocks.

![Side view](images/side.jpg)

## 9. Final assembly

![Wiring behind the front panel](images/inside-wiring.jpg)

1. Mount the meters, LCD, switch and LEDs on the front panel. Connect the ESP32-C3 with plugs, so it can come out again.
2. Fit the USB-C socket in the back panel and connect it to the ESP32-C3.
3. With the power off, check again that 5V, 3V3 and GND are separate, and that the backlight (−) wire doesn't touch GND.
4. Plug in USB. The backlight fades in, the needles sweep once, and the LCD says "Waiting for PC".
5. Run all the tests again before closing the box: `T`, `F 255`, `D 1000`, and the switch in all three positions.
6. Screw on both panels.
7. Start the [RetroMeter app](../app/README.md) on Windows, or the [Python script](../pc/README.md) on Linux.

![Back panel with the USB-C socket](images/back.jpg)

## 10. Troubleshooting

| Problem | Look at |
|---|---|
| LCD lights up without text | The contrast trimmer on the LCD backpack |
| LCD stays dark or is not found | Send `I`. It lists the I2C addresses that answer. The LCD is usually 0x27 or 0x3F |
| Two needles move together | ADDR is not free on DAC B or C (section 2), or a select pin is bad. Measure it: it should switch between about 0 and 3.3 V |
| Random I2C errors | Too many pull-ups (section 2), or wires that are too long |
| Backlight always fully on | The joined (−) wire touches GND, or the transistor is the wrong way round |
| Backlight looks dim | The firmware limits brightness to 60 % at first. `X 100` allows full brightness |
| A needle pushes left | The meter's wires are swapped |
| The switch sides are swapped | Swap its two outer wires, or set `SWITCH_REVERSED = true` in the firmware |
| The app or an upload can't open the port | Another program has it: the app (Exit from its icon by the clock), the Python script or a serial monitor |
| Upload does not start | Hold BOOT, tap RESET, release BOOT, then upload |

## 11. Changes made during the build

| Change | Before | Now | Why |
|---|---|---|---|
| Power | MT3608 boost converter | USB 5 V only | Everything in the build runs from 5 V or 3.3 V |
| Backlight | One LED filament | 4 LEDs (logo and 3 meters), 100 Ω each, switched by a 2N2222 on GPIO7 | Lights the logo and each meter |
| CPU and GPU meters | CPU on DAC C, GPU on DAC A | CPU on DAC A, GPU on DAC C | Swapped in firmware only (1.4) |
| GPU select pin | GPIO4 | **GPIO0** (firmware 1.5) | GPIO4 on this board reads 1.4 V with nothing connected, so it is probably damaged. The GPU needle followed the CPU |
| DAC B and C boards | 10 kΩ from ADDR to GND | Removed | It held the select line down |
| PWR light resistor | 100 Ω | 150 to 220 Ω in this design | 100 Ω gives a red LED about 29 mA. The original box still has 100 Ω and will be changed later |
| Calibration | At 100 % | At 70 % | The CPU needle stops at about 92 |
| LCD | Backlight but no text | Text shows | Fixed by checking the contrast (LCD pin 3, VO). The exact fix was not written down |
| Backlight effects | Brightness only | Breathing, heartbeat, candle, blink, activity (firmware 1.6) | Added together with the Windows app |
| PC software | Python script and LibreHardwareMonitor | One Windows app | Nothing else to start. The script still works and is the way to go on Linux |

The names `filament` and `FILAMENT_CAP_PERCENT` in the code are left over from the first design. They control the four LEDs.

If GPIO4 works on your board, you still don't need to change anything. The firmware expects GPIO0.

### A version without the level shifter

[`wiring-3v3.html`](wiring-3v3.html) shows a 3.3 V variant with the same firmware. **It was not built.** The DACs run from
3.3 V, each meter gets 5.6 kΩ plus a 1 kΩ trimmer, and the I2C pull-ups may go to 3.3 V only. The LCD stays on 5 V and may
need its own small level shifter.

## 12. Not measured or not confirmed

- The 30 % reading after calibration.
- The real USB current. The numbers in section 4 are calculated.
- Which I2C pull-ups were removed on the original boards.
- The USB-C socket's hole (11 mm) and flange (14 mm), and the front panel openings, which come from photos.
