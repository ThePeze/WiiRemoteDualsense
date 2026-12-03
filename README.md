# Wii Remote Play Pad

Turn a **Nintendo Wii Remote + Nunchuk** into a **virtual PlayStation DualShock 4 controller** on Windows. The app translates the Nunchuk stick, Wii Remote buttons, and pointer/tilt motion into controller inputs that can be used by applications such as PlayStation Remote Play.

> **Project status: experimental.** This is an unofficial community project. It is not affiliated with Nintendo, Sony Interactive Entertainment, or Rockstar Games. The corrected source includes fixes for compile errors reported against the first archive, but it has not been built and tested on a Windows machine with physical Wii Remote hardware in this environment. The virtual-controller driver used by this project has been archived by its maintainer, and Sony does not document this virtual-controller setup as an officially supported Remote Play configuration. Read the limitations below before installing it.

## Features

- Reads a Wii Remote and attached Nunchuk over Bluetooth.
- Maps the Nunchuk analogue stick to the DualShock 4 left stick.
- Maps Nunchuk **C/Z** and Wii Remote buttons to PlayStation shoulder, trigger, and face buttons.
- Maps Wii Remote pointing to the DualShock 4 right stick using the IR camera and a powered sensor bar.
- Includes an accelerometer-tilt aiming fallback when IR tracking is unavailable or disabled.
- Provides aim calibration, sensitivity, and axis-reversal controls.
- Releases all virtual inputs if fresh Wii Remote reports stop arriving, helping prevent stuck buttons after a disconnection or sleep timeout.
- Includes a Windows setup script that restores dependencies, builds the application, and launches it.

## Controller mapping

| Wii controller input | Virtual DualShock 4 output | Notes |
|---|---|---|
| Nunchuk analogue stick | Left analogue stick | Both axes |
| Nunchuk **C** | **L1** | Digital button |
| Nunchuk **Z** | **L2** | Digital full trigger press |
| Wii Remote **A** | **Cross (✕)** | Face button |
| Wii Remote **B** (underside trigger) | **R2** | Digital full trigger press |
| Wii Remote **1** | **R1** | Digital button |
| Wii Remote **2** | **Triangle (△)** | Face button |
| Wii Remote **+** | **Square (□)** | Face button |
| Wii Remote **−** | **Circle (○)** | Face button |
| Wii Remote **Home** | **Options** | Menu button |
| Wii Remote D-pad | DualShock 4 D-pad | Diagonal directions are supported |
| Wii Remote pointing / tilt | Right analogue stick | IR preferred; accelerometer fallback |

**Trigger limitation:** Nunchuk Z and Wii Remote B are treated as fully pressed or released. The hardware input is not translated into gradual analogue trigger pressure. The app does not currently map the PlayStation touchpad, PS button, L3, or R3.

## How it works

The application acts as a local input bridge. It does not modify a game, inject code into PlayStation Remote Play, or communicate with the console directly.

```mermaid
flowchart LR
    A[Wii Remote + Nunchuk] -->|Bluetooth| B[WiimoteLib]
    B --> C[Input snapshot]
    C --> D[Button and stick mapping]
    C --> E[IR / accelerometer aim processing]
    D --> F[ViGEm Client]
    E --> F
    F --> G[ViGEmBus driver]
    G --> H[Virtual DualShock 4]
    H --> I[Windows apps / PS Remote Play]
```

1. **Input:** `WiimoteLib` reads the Wii Remote's buttons, accelerometer, IR camera, and Nunchuk state over Bluetooth.
2. **Translation:** The app converts those readings into DualShock 4 buttons, D-pad directions, and left/right stick values.
3. **Aiming:** IR pointer coordinates are preferred. If IR data is not available, the app estimates pitch and roll from the accelerometer.
4. **Virtual output:** `Nefarius.ViGEm.Client` sends the translated state to the ViGEmBus driver, which exposes a virtual DualShock 4 to Windows.
5. **Failsafe:** If Wii Remote data becomes stale for approximately 350 ms, the app neutralizes the virtual controller rather than holding the last input indefinitely.

The app checks output on an 8 ms timer (up to approximately 125 updates per second). The Wii Remote's actual report rate and Bluetooth connection determine the effective input responsiveness.

## Requirements

### Hardware

- A Windows 10 or Windows 11 PC (64-bit).
- A Bluetooth adapter that can connect to Bluetooth HID devices. Compatibility varies between adapters and drivers; some newer adapters have trouble with the Wii Remote's older Bluetooth behaviour.
- A Nintendo Wii Remote.
- A Nunchuk attached to the Wii Remote's extension socket.
- **Recommended for aiming:** an infrared Wii sensor bar with two visible IR emitters, powered and placed above or below the monitor.

The sensor bar is only an infrared light source. It does **not** pair with Windows and does not need to be connected as a USB controller. A USB-powered bar can use USB only for power.

### Software and drivers

- **ViGEmBus 1.22.0** — required to create the virtual DualShock 4. Install the x64 driver from the [official ViGEmBus release page](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0).
- **.NET Framework 4.8** — application target framework. It is normally available on supported Windows 10/11 installations.
- **.NET SDK** — required to build from source. `Start-Install.cmd` installs the .NET 10 SDK under the current user's profile if the `dotnet` command is not found.
- **Internet access for first setup** — required to download the SDK (when needed) and restore the NuGet packages.

### Important driver warning

The [ViGEmBus repository is archived](https://github.com/nefarius/ViGEmBus) and read-only; version **1.22.0** is its final upstream release. It is a legacy kernel driver and is no longer actively maintained. Install it only from the official Nefarius release page, and only if you are comfortable installing an end-of-life virtual gamepad driver. Do not disable Windows driver-signature enforcement or antivirus protection to install it.

## Installation and first launch

### 1. Install ViGEmBus

1. Open the [official ViGEmBus 1.22.0 release](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0).
2. Download and run the x64 installer for your 64-bit Windows PC.
3. Approve the Windows administrator prompt.
4. Restart Windows if the installer requests it.

The project launcher checks for the ViGEmBus driver file. If it is missing, the script opens the official release page and stops; it does **not** silently install the driver.

### 2. Pair the Wii Remote with Windows

1. Connect the Nunchuk to the Wii Remote's extension socket.
2. Open **Settings → Bluetooth & devices → Add device → Bluetooth** in Windows.
3. Hold **1 + 2** on the Wii Remote until its LEDs flash. On models with a red **SYNC** button inside the battery compartment, that can also start pairing mode.
4. Select the Nintendo Wii Remote. It may appear as `Nintendo RVL-CNT-01`.
5. If Windows asks for a PIN, select **Skip**, **Pair without a code**, or the equivalent option if available. Do not enter a guessed PIN.
6. If pairing fails, remove the device from Windows and retry. The older Wii Remote Bluetooth protocol is not handled equally well by every adapter/driver combination.

The Nunchuk is not paired separately; it communicates through the Wii Remote.

### 3. Build and launch the app

1. Download or clone this repository.
2. Extract it to a writable folder, for example `Documents\WiiRemotePlayPad`.
3. Double-click **`Start-Install.cmd`**.
4. Follow any prompt to install the .NET SDK or the ViGEmBus driver. If you install ViGEmBus during this step, restart if requested and run `Start-Install.cmd` again.
5. Wait for NuGet restore and the Release build to finish. The app should launch automatically.

No Visual Studio installation is required. The launcher uses PowerShell and the .NET CLI. Once built, the executable is located at:

```text
bin\Release\net48\WiiRemotePlayPad.exe
```

For subsequent sessions, you can launch that executable directly. The Wii Remote must still be paired and awake.

## Configure aiming

### Recommended: IR sensor bar

IR tracking provides the most useful screen-relative pointing behaviour available in this project.

1. Place the sensor bar horizontally above or below the monitor, roughly centred.
2. Power the bar and make sure its two IR points are visible from the front of the Wii Remote.
3. Start the app and click **Connect Wii Remote**.
4. Check the status text. It should report **`2 IR points`** when both emitters are being tracked.
5. Point the Wii Remote at the centre of the display and click **Calibrate aim (point at screen centre)**.
6. Move the remote left, right, up, and down. Adjust **Aim sensitivity** if the right stick moves too little or too much.
7. Use **Reverse aim X** or **Reverse aim Y** if an axis moves in the wrong direction.

The app uses the midpoint of the two detected IR points as its reference. Keep the sensor bar fixed after calibration. If the bar is moved, calibrate again.

### Fallback: accelerometer tilt

When **Use the Wii Remote IR camera** is disabled, or the app cannot see both IR points, it uses the accelerometer to estimate remote tilt.

1. Hold the Wii Remote in the position you want to use as the neutral aiming pose.
2. Click **Calibrate aim (point at screen centre)**.
3. Tilt the remote to move the right stick.

This is an estimate based on gravity direction, not true gyroscope tracking. It cannot reliably distinguish all rotations and translations of the remote, so it is less precise than IR tracking. **Wii MotionPlus gyro data is not currently used.**

### Aim settings

- **Use the Wii Remote IR camera:** enabled by default; uses IR tracking whenever two points are visible.
- **Aim sensitivity:** adjustable from 0.50× to 4.00×; default is 1.80×.
- **Reverse aim X / Y:** reverses the corresponding aiming axis.
- **Reverse Nunchuk stick Y:** reverses the vertical direction of the left stick.

## Use with PlayStation Remote Play

1. Launch **Wii Remote Play Pad**.
2. Click **Connect Wii Remote** and confirm the status shows **`Virtual DualShock 4 active`**.
3. Start the official PlayStation Remote Play app on Windows and connect to your PS5 or PS4.
4. Test the controller in a console menu before starting a game.

> **Compatibility notice:** Sony's [official Remote Play requirements](https://www.playstation.com/en-us/support/games/playstation-remote-play-on-pc-and-mac/) list DualSense, DualSense Edge, and DUALSHOCK 4 controllers for Windows Remote Play, with a USB cable specified for the PC connection. This project exposes a **virtual** DUALSHOCK 4 through ViGEmBus. Sony does not document this virtual-controller bridge as an officially supported setup, so Remote Play may or may not recognise it depending on the app version and Windows configuration. This project cannot guarantee compatibility with any particular game or Remote Play release.

## Troubleshooting

| Problem | What to check |
|---|---|
| The launcher says ViGEmBus is missing | Install ViGEmBus 1.22.0 from the official release page, approve the administrator prompt, restart if requested, then run `Start-Install.cmd` again. |
| `dotnet` or SDK setup fails | Check your internet connection. The launcher downloads the .NET 10 SDK installer from Microsoft only when no `dotnet` command is available. You can also install a compatible .NET SDK manually and rerun the launcher. |
| NuGet restore fails | Check internet access and retry. The project restores `WiimoteLib` and `Nefarius.ViGEm.Client` from NuGet. |
| Wii Remote is not found | Pair it in Windows Bluetooth settings first. Wake it with **1 + 2**, then click **Connect Wii Remote**. Try removing and pairing it again if necessary. |
| Nunchuk is not detected | Unplug and firmly reconnect the Nunchuk to the Wii Remote, then disconnect and reconnect the app. Check the status text for **Nunchuk detected**. |
| Status says `IR bar not seen` | Power the sensor bar, check that it has two working IR emitters, and ensure the bar is visible from the front of the Wii Remote. Ordinary visible-light LEDs are not a substitute for IR emitters. |
| Aim moves in the wrong direction | Toggle **Reverse aim X** and/or **Reverse aim Y**, then recalibrate. |
| Aim jitters or feels too sensitive | Lower **Aim sensitivity**, ensure both IR points remain visible, and keep the sensor bar stationary. |
| Remote Play does not recognise the virtual pad | First check whether Windows sees the virtual controller. Run `joy.cpl` from the Start menu or Run dialog and look for the virtual DualShock 4. If it appears there but not in Remote Play, the virtual-controller route may not be supported by that Remote Play version. |
| Buttons remain active or the remote goes idle | Wake the Wii Remote with **1 + 2** and reconnect. The app is designed to neutralize the virtual controller when fresh input reports stop arriving. |

## Build from source

### Prerequisites

- Windows 10/11 (64-bit).
- A .NET SDK installed and available as `dotnet` in `PATH`.
- Internet access for the first NuGet restore.
- ViGEmBus installed if you intend to run the application and create a virtual controller.

### Build commands

Open PowerShell in the project directory and run:

```powershell
dotnet restore .\WiiRemotePlayPad.csproj
dotnet build .\WiiRemotePlayPad.csproj --configuration Release --no-restore
```

Or run the included build helper:

```powershell
.\Build.ps1
```

The project targets **.NET Framework 4.8** and uses the .NET SDK-style Windows Forms project system. No Visual Studio IDE is required.

### NuGet dependencies

| Package | Version | Purpose |
|---|---:|---|
| [`WiimoteLib`](https://www.nuget.org/packages/WiimoteLib/1.7.0) | 1.7.0 | Reads Wii Remote, Nunchuk, accelerometer, and IR camera data |
| [`Nefarius.ViGEm.Client`](https://www.nuget.org/packages/Nefarius.ViGEm.Client/1.21.256) | 1.21.256 | Sends virtual DualShock 4 input to ViGEmBus |
| `Microsoft.NETFramework.ReferenceAssemblies.net48` | 1.0.3 | Provides .NET Framework 4.8 reference assemblies for SDK builds |

`WiimoteLib` 1.7.0 is a legacy package (last updated in 2011). The source uses its 1.7.0 data structures for Nunchuk, IR, and accelerometer input.

## Project structure

```text
WiiRemotePlayPad/
├── MainForm.cs              # UI, Bluetooth input, aiming, and controller mapping
├── Program.cs               # Windows Forms entry point
├── WiiRemotePlayPad.csproj  # .NET Framework 4.8 project and NuGet dependencies
├── Start-Install.cmd        # Double-click setup and launch entry point
├── Install-And-Run.ps1      # Driver check, local SDK bootstrap, restore, build, launch
├── Build.ps1                # Restore and build helper
└── README.md
```

## Known limitations

- ViGEmBus is an archived, end-of-life driver. It may not receive security, compatibility, or Windows updates.
- Sony does not officially document virtual DS4 devices as a supported Remote Play input path.
- IR aiming requires a powered sensor bar with two visible IR emitters.
- Accelerometer aiming is a fallback and is not equivalent to gyro aiming.
- Wii MotionPlus gyro data is not implemented.
- L2 and R2 are digital full-press inputs, not analogue-pressure inputs.
- The current mapping does not include PS, touchpad, L3, or R3 controls.
- Bluetooth behaviour differs across Wii Remote revisions and PC adapters.

## Third-party components and acknowledgements

- [WiimoteLib](https://github.com/BrianPeek/WiimoteLib) — Wii Remote and Nunchuk input library. The NuGet package used here is [WiimoteLib 1.7.0](https://www.nuget.org/packages/WiimoteLib/1.7.0).
- [ViGEmBus](https://github.com/nefarius/ViGEmBus) — virtual gamepad bus driver; archived by its maintainer.
- [ViGEmClient](https://github.com/nefarius/ViGEmClient) — client SDK used to communicate with ViGEmBus.
- [PlayStation Remote Play support](https://www.playstation.com/en-us/support/games/playstation-remote-play-on-pc-and-mac/) — Sony's official controller and PC requirements.

The third-party libraries and driver remain subject to their own licences and terms. **This repository does not currently include an application-level `LICENSE` file.** Do not assume that the application source is licensed under the same terms as any dependency. Add an explicit licence before publishing if you want to grant others permission to reuse or redistribute the project.
