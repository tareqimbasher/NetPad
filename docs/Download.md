# Downloads

### Official Installers

You can download officials installers for Windows, macOS and Linux from
the [Releases](https://github.com/tareqimbasher/NetPad/releases) page on GitHub.

NetPad comes in 2 variants:

- **Electron:** The current stable package. Installers start with `netpad`
- **Native (vNext):** Uses a native desktop shell built with [Tauri](https://tauri.app/) instead of Electron, resulting in a lighter package that uses fewer system resources. Installers start with `netpad_vnext`

Both variants have the same features and are equally maintained. The Native (vNext) variant is planned to become the main package, at which point the Electron variant may be deprecated.

### Unofficial Packages

These packages are maintained by community members.

| Installer                                                                                                                                                                       | Channel    | Command                                                                                                    |
|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------|------------------------------------------------------------------------------------------------------------|
| [![AUR Version](https://img.shields.io/aur/version/netpad-bin)](https://aur.archlinux.org/packages/netpad-bin)                                                                  | **stable** | `yay -S netpad-bin`                                                                                        |
| [![AUR Version](https://img.shields.io/aur/version/netpad-vnext-bin)](https://aur.archlinux.org/packages/netpad-vnext-bin)                                                      | **vNext**  | `yay -S netpad-vnext-bin`                                                                                  |
| [![WinGet Package Version](https://img.shields.io/winget/v/TareqImbasher.NetPad?color=%23097bbb)](https://winstall.app/apps/TareqImbasher.NetPad)                               | **stable** | `winget install --id=TareqImbasher.NetPad  -e`                                                             |
| [![WinGet Package Version](https://img.shields.io/winget/v/TareqImbasher.NetPad.vNext?color=%23097bbb)](https://winstall.app/apps/TareqImbasher.NetPad.vNext)                   | **vNext**  | `winget install --id=TareqImbasher.NetPad.vNext  -e`                                                       |
| [![Scoop Version](https://img.shields.io/scoop/v/netpad?bucket=https%3A%2F%2Fgithub.com%2Fzeldrisho%2Fscoop-bucket&color=%23097bbb)](https://github.com/zeldrisho/scoop-bucket) | **vNext**  | `scoop bucket add zeldrisho https://github.com/zeldrisho/scoop-bucket`<br>`scoop install zeldrisho/netpad` |

> Currently, the installers published in GitHub releases are the only installers published by NetPad maintainers.
> Unofficial packages are maintained by 3rd parties.

# Updates <!-- {docsify-ignore} -->

NetPad automatically checks for updates each time you start the application and will notify you when a new version is
available.

Automatic updates are not supported, but will be added in the future to make updating as seamless as possible. Stay
tuned for future updates!