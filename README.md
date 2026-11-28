# RazerPad Control

Windows controller for the Razer cooling pad. The current dashboard provides cooling controls, a thermal timeline, lighting effects, color editing, personal presets and a live lighting preview.

## Run

Download the repository and open `app/RazerPad Control.exe`. Keep all three executables in the `app` folder together. The app stores its settings and lighting presets alongside the executables.

## Build the dashboard

Run `build.cmd` on Windows with .NET Framework 4 installed. It builds the dashboard from `modern` and creates the controller engine in `app`. Run `Start-RazerPad.cmd` to open it.

The dashboard uses the compiled controller in `app/RazerPadFan.exe`. The build script produces a companion engine from that exact binary, with a shutdown lighting fix. The older controller source in `src` is retained for reference and does not reproduce the current compiled controller. The original license is in LICENSE.
