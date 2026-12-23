# RetroMeter bill of materials

**Creator:** Sina Jahanbakhsh

**Plan A** = 5 V with level shifter (recommended, `wiring.html`). **Plan B** = 3.3 V without shifter (`wiring-3v3.html`, not built). The column *Plan* shows where each part is used.


## Core

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | ESP32-C3 Super Mini | USB-C, native USB | A + B | Have it |
| 3 | MCP4725 DAC board | HW-315 clone or SparkFun breakout, 12-bit I2C | A + B | Have it. Free the ADDR pin on DAC B and C (see notes) |
| 1 | LCD1602 + HW-61 I2C backpack | 5 V LCD, PCF8574 backpack | A + B | Have it |
| 3 | VU meter | 500 µA, coil measured ≈ 396 Ω | A + B | Have it. Check polarity with an AA + 4.7 kΩ |
| 1 | USB-C cable | data + power (not charge-only) | A + B |  |

## I2C

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | Level shifter, 4-channel | BSS138 bidirectional module | A only | Plan A only |
| 1 | Level shifter, 2-channel | BSS138 module, or reuse 2 channels of a 4-ch | optional | Plan B, only if the LCD is blank or glitchy |

## Meters

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 3 | Resistor 8.2 kΩ | 1 %, 1/4 W metal film | A only | Meter series resistor at 5 V |
| 3 | Trimmer 2 kΩ | multiturn, 3296W (marked 202) | A only | Full-scale calibration at 5 V |
| 3 | Resistor 5.6 kΩ | 1 %, 1/4 W metal film | B only | Meter series resistor at 3.3 V |
| 3 | Trimmer 1 kΩ | multiturn, 3296W (marked 102) | B only | Full-scale calibration at 3.3 V |
| 3 | Diode 1N4148 | small signal | A + B | Across each meter, cathode to + |

## Backlight LEDs

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 4 | LED + 100 Ω resistor | one resistor per LED, 1/4 W | A + B | Have it. Logo + 3 meters, about 17 mA each. Use 150 Ω for red or yellow LEDs |
| 1 | NPN transistor 2N2222 | PN2222A, TO-92 (or metal TO-18) | A + B | Between the joined LED (−) wire and GND. Check the pinout, it varies |
| 1 | Resistor 470 Ω | 1/4 W | A + B | Base resistor, about 5 mA base current |
| 1 | Resistor 10 kΩ | 1/4 W | A + B | Base pull-down to GND, keeps the LEDs off at boot |

## Disk LED

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | LED 3 mm or 5 mm | any colour | A + B | Disk activity light |
| 1 | Resistor 330 Ω | 1/4 W | A + B | About 4 mA from GPIO10 |

## PWR LED

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | LED | red | A + B | Always on while USB power is present |
| 1 | Resistor 150 to 220 Ω | 1/4 W | A + B | From 5V to the LED. Gives a red LED about 13 to 19 mA |

## LCD page switch

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | Mini toggle switch | ON-OFF-ON, MTS-103, 3 pins (SPDT, centre off) | A + B | Have it. Picks the LCD page. Check the centre is really off (an MTS-102 is ON-ON, only 2 positions) |
| 2 | Resistor 10 kΩ | 1/4 W, 1 % or 5 % | A + B | Divider on GPIO1: one to 3V3, one to GND. Holds 1.65 V in the centre position |
| 1 | Capacitor 100 nF | ceramic (104) | A + B | GPIO1 to GND, steadies the ADC reading |

## Power

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | PTC resettable fuse 0.5 A | MF-R050 (through-hole) or 1206/1812 SMD 0.5 A hold | A + B | Between ESP32 5V pin and the rest |
| 1 | Capacitor 100 µF | electrolytic, 10 V or 16 V | A + B | 5 V rail, after the fuse |
| 2 | Capacitor 100 nF | ceramic (104) | A + B | One on 5 V, one on 3V3 near the DACs |

## Build

| Qty | Part | Spec | Plan | Notes |
|---|---|---|---|---|
| 1 | Perfboard / prototype PCB | about 7 × 9 cm | A + B |  |
| 1 set | Pin headers + Dupont or JST-XH connectors | 2.54 mm | A + B | Makes the meters and LCD unpluggable |
| — | Hook-up wire | 24–26 AWG, several colours | A + B | Keep I2C wires under 30 cm |
| 1 | USB power meter | USB-A or USB-C inline | optional | Optional: check the real current draw |

## Board preparation

- **DAC A**: leave the ADDR jumper as it is (A0 to GND, address 0x60).
- **DAC B and C**: cut the ADDR jumper trace if there is one, and on HW-315 boards remove the 10 kΩ resistor from ADDR to GND, so A0 is free. Then wire A0 to its select line.
- **Pull-ups (the 472 resistors)**: both plans need some removed. Where a board has a pull-up solder jumper, cutting it does the same job as desoldering.
  - Plan A: remove the two 472s on **two** of the DACs. Keep them on one DAC and on the HW-61.
  - Plan B: remove them on **two** DACs **and** on the HW-61. Keep them only on one DAC (it sits at 3.3 V).

## Backlight switch: 2N2222 and alternatives

The build uses a 2N2222 with a 470 Ω base resistor. Alternatives: another NPN with the same wiring, or a logic-level MOSFET (fully on at 2.5–3.3 V) with a 100 Ω gate resistor. The four LEDs take about 70 mA together, so almost any current rating is plenty.

| Rating | Part | Package | Ratings | On at 3.3 V | Notes |
|---|---|---|---|---|---|
| Chosen | 2N2222 / PN2222A (NPN transistor) | TO-92 or TO-18 (through-hole) | 40 V, 600 mA | ≈ 0.2 V drop when on | Your pick. 470 Ω base resistor, 10 kΩ base to GND. Check E/B/C pinout, it differs between versions. |
| Best | AO3400A | SOT-23 (SMD) | 30 V, 5.7 A | ≈ 0.05 Ω at 2.5 V | Fully on at 3.3 V. Cheap and very common. Needs a SOT-23 adapter board for perfboard. |
| Best | SI2302 / A2SHB | SOT-23 (SMD) | 20 V, 2.5 A | ≈ 0.1 Ω at 2.5 V | Same footprint as AO3400, often sold in the same kits. |
| Best | IRLML2502 / IRLML6244 | SOT-23 (SMD) | 20 V, 4 A / 6 A | ≈ 0.05 Ω at 2.5 V | International Rectifier parts, made for 2.5 V gate drive. |
| Good | IRLZ44N | TO-220 (through-hole) | 55 V, 47 A | ≈ 0.03 Ω at 4 V, fine at 3.3 V for this load | Huge overkill, but the easiest logic-level through-hole part to find. Check the L: IRLZ, not IRFZ. |
| Good | IRLB8721 | TO-220 (through-hole) | 30 V, 62 A | ≈ 0.01 Ω at 4.5 V, threshold 1.35–2.35 V | Great at 3.3 V gate drive. |
| Good | IRL540N / FQP30N06L | TO-220 (through-hole) | 100 V / 60 V | logic-level, threshold up to 2–2.5 V | Fine for this load at 3.3 V. |
| Good | BC337 / S8050 (NPN transistor) | TO-92 (through-hole) | 45 V, 500–800 mA | ≈ 0.2 V drop when on | Same wiring as the 2N2222 (470 Ω base). Not BC547 (100 mA max). |
| Avoid | IRFZ44N, IRF540N, IRF3205, IRF520 | TO-220 | — | need about 10 V on the gate | Not logic-level: only half-on at 3.3 V. Easy to confuse with IRLZ44N. |
| Avoid | 2N7000, BS170, 2N7002 | TO-92 / SOT-23 | 60 V, 0.2–0.5 A | several ohms at 3.3 V, threshold up to 3 V | May not switch fully at 3.3 V, and not worth the risk here. |
