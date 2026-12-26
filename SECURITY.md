# Security policy

## Supported versions

Only the [latest release](https://github.com/mohitkap12-a11y/modern-device-manager/releases/latest) gets security fixes.

## Report a vulnerability

Please don't describe it in a public issue. Use GitHub's private form instead: open the [Security tab](https://github.com/mohitkap12-a11y/modern-device-manager/security) and choose **Report a vulnerability**.

If that button isn't there, open an issue that says only that you have a security report, with no details, so that a private way to send it can be set up.

Please include:

- the app's version, from **About**, and whether you use the installer or the portable version
- your version of Windows, and whether your PC is x64 or ARM64
- the steps that show the problem, and what someone could do with it

## Good to know when you look for problems

- **Administrator rights:** the app asks for them if your account has them, because Windows needs them to change devices and drivers. Without them it only shows devices.
- **Drivers:** installing one goes through Windows' own driver installation, with its signature checks. The app doesn't turn those off.
- **Network:** the app has no accounts, no analytics and no update check of its own. It searches Windows Update when you choose to search automatically for a driver, and Help opens a web page in your browser.
- **Installed or portable:** the installer puts the app in Program Files, where changing it takes administrator rights. The portable version unpacks its files into your temporary folder when it runs, so prefer the installer on a PC you share.
- **Downloads:** releases are built by [GitHub Actions](.github/workflows/release.yml) in this repository. They are not code-signed. `SHA256SUMS.txt` in each release lets you check that a download is complete and unchanged.

Problems in Windows itself, or in a driver, belong with the company that makes it.
