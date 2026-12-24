# Modern Device Manager

A device manager for Windows 10 and 11, built with WinUI 3 (Windows App SDK 2.7) and .NET 10. It uses the same Windows interfaces as the built-in Device Manager: SetupAPI, Configuration Manager and NewDev.

This is an independent app. It is not made or endorsed by Microsoft. Device icons, class names and status messages are read from Windows while the app runs, and none are included here.

## What it does

- All eight views: devices by type, connection, container and driver, drivers by type and device, resources by type and connection. Hidden devices too.
- Search across names, drivers and hardware IDs.
- Update, roll back, enable, disable and uninstall, with the same warnings as Windows.
- Driver updates from this computer, a folder, a list, an INF file or Windows Update.
- Add and remove driver packages, and add legacy hardware.
- General, Driver, Details, Events, Resources and Power for each device, beside the tree or in a window of its own.
- Follows devices as they come and go.

## What it leaves to Windows

- Pages that a driver brings itself, such as Advanced, Port Settings or Volumes, open in the classic window they were made for.
- Resource settings can be changed by hand on a few old devices. That opens Windows' own page.
- Rolling back doesn't ask for a reason. Console features of `devmgmt.msc`, such as customizing the console, are not included.

## Run it

`ModernDeviceManager.exe` is one file for 64-bit Intel and AMD PCs (x64). Nothing has to be installed first. It asks for administrator rights if your account has them, and shows devices without letting you change them if not. The exe is not signed, so Windows shows a SmartScreen warning the first time.

## Build it

On Windows, with the .NET 10 SDK or newer:

```
dotnet publish src/ModernDeviceManager -c Release -r win-x64 -p:PublishSingleFile=true -o out
```

## Tests

- `dotnet run --project tests/EngineCheck` checks the device code and reads the devices of the PC it runs on. It changes nothing.
- `tests/AppRun/all.ps1` drives the app through every view and tab. It changes nothing.
- `tests/AppRun/change.ps1` installs, disables, replaces and removes real devices and drivers. Use it on a throwaway machine only.

The *Windows run* workflow does this on GitHub's machines and saves pictures of the app to the `output-` branches.
