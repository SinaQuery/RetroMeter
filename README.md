# RetroMeter

**Creator:** Sina Jahanbakhsh

A retro desk instrument that shows what your PC is doing. Three analog meters show CPU, GPU and RAM load, a small LCD
shows temperatures, network or power, and the lights follow the PC. One USB-C cable carries power and data.

![RetroMeter](docs/images/front.jpg)

## The idea

PC monitoring today lives on screens: more numbers, more graphs, one more window. RetroMeter takes it the other way, back
to analog.

Real needles swing with your CPU, GPU and memory. Warm light glows behind the dials, and a small LCD fills in the details,
all in a wood and brass case that looks like it came from an old hi-fi rack. It brings back the nostalgia of vintage
instruments, when you could read a machine at a glance and enjoy looking at it.

I couldn't find anything quite like it, so I built it.

*Sina Jahanbakhsh*

## Build one

Start with the **[hardware build guide](docs/BUILD.md)**. It goes from the bare boards to the closed box, and lists every
change made during the original build.

## Use it

- **Windows:** the [RetroMeter app](app/README.md) has a live 3D view, LCD settings and light effects.
- **Linux, or without the app:** the [Python script](pc/README.md).

![The Windows app](docs/images/app.png)

## What is in here

| Folder | Contents |
|---|---|
| [`docs/`](docs/BUILD.md) | Build guide, [parts list](docs/BOM.md), wiring diagrams, pictures |
| [`firmware/retrometer/`](firmware/retrometer/README.md) | ESP32-C3 firmware 1.6 (PlatformIO) and its serial commands |
| [`app/`](app/README.md) | Windows app: source, libraries and build script |
| [`pc/`](pc/README.md) | Python script for Windows and Linux |
| [`enclosure/`](enclosure/) | Box drawings (PDF), 3D model (STEP and an HTML viewer) and their source |
| [`meter-faces/`](meter-faces/README.md) | Printable meter faces and labels |

The `.html` files need to be downloaded and opened in a browser.

## License

[MIT](LICENSE). You may use, change and share this work, as long as you keep the copyright notice with Sina Jahanbakhsh's
name. The third-party parts below keep their own licenses.

## Credits

Designed and built by Sina Jahanbakhsh.

The Windows app contains LibreHardwareMonitor, WebView2, three.js and other libraries, which keep their own licenses. See
[`app/THIRD-PARTY-NOTICES.md`](app/THIRD-PARTY-NOTICES.md). The lettering on the meter faces is Barlow Condensed (SIL Open
Font License).
