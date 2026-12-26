# Modern Device Manager

A device manager for Windows 10 and 11, built with WinUI 3 (Windows App SDK 2.7) and .NET 10. It uses the same Windows interfaces as the built-in Device Manager: SetupAPI, Configuration Manager and NewDev.

This is an independent app. It is not made or endorsed by Microsoft. Device icons, class names and status messages are read from Windows while the app runs, and none are included here.

![Modern Device Manager in light mode](docs/light.png)

![Modern Device Manager in dark mode](docs/dark.png)

## What it does

- All eight views: devices by type, connection, container and driver, drivers by type and device, resources by type and connection. Hidden devices too.
- Search across names, drivers and hardware IDs.
- Update, roll back, enable, disable and uninstall, with the same warnings as Windows.
- Driver updates from this computer, a folder, a list, an INF file or Windows Update.
- Add and remove driver packages, and add legacy hardware.
- General, Driver, Details, Events, Resources and Power for each device, beside the tree or in a window of its own.
- Follows devices as they come and go.
- Follows Windows' light or dark setting.

## What it leaves to Windows

- Pages that a driver brings itself, such as Advanced, Port Settings or Volumes, open in the classic window they were made for.
- Resource settings can be changed by hand on a few old devices. That opens Windows' own page.
- Rolling back doesn't ask for a reason. Console features of `devmgmt.msc`, such as customizing the console, are not included.

## Get it

Download from the [latest release](https://github.com/mohitkap12-a11y/modern-device-manager/releases/latest):

| Your PC | Installer | Without installing |
| --- | --- | --- |
| 64-bit Intel or AMD | `…-x64-setup.exe` | `…-x64-portable.exe` |
| ARM, such as Snapdragon | `…-arm64-setup.exe` | `…-arm64-portable.exe` |

It needs Windows 11, or Windows 10 version 2004 or newer. Nothing else has to be installed first. To check your processor, open **Settings > System > About** and look at **System type**.

The files are not signed, so Windows shows a SmartScreen warning the first time. Choose **More info**, then **Run anyway**. `SHA256SUMS.txt` in the release lets you check a download.

The app asks for administrator rights if your account has them, and shows devices without letting you change them if not.

## Build it

On Windows, with the .NET 10 SDK or newer:

```
dotnet publish src/ModernDeviceManager -c Release -r win-x64 -p:PublishSingleFile=true -o out
```

Use `win-arm64` for ARM PCs. The installers are made with Inno Setup from `installer/ModernDeviceManager.iss`.

## Tests

- `dotnet run --project tests/EngineCheck` checks the device code and reads the devices of the PC it runs on. It changes nothing.
- `tests/AppRun/all.ps1` drives the app through every view and tab. It changes nothing.
- `tests/AppRun/change.ps1` installs, disables, replaces and removes real devices and drivers. Use it on a throwaway machine only.

## Release

1. Set the version in `src/ModernDeviceManager/ModernDeviceManager.csproj` and write `docs/releases/<version>.md`.
2. Push a tag with the same version, such as `v1.0.0`.

The *Release* workflow builds both processors, installs, uses and uninstalls each installer on a real Windows machine, and publishes only if that works. Run it by hand to try everything without publishing.

The *Windows run* workflow runs one test script on GitHub's machines and saves pictures of the app to the `output-` branches.

## License

[MIT](LICENSE). The parts of .NET and the Windows App SDK that come with the app have [their own terms](THIRD-PARTY-NOTICES.md). To report a security problem, see [SECURITY.md](SECURITY.md).
