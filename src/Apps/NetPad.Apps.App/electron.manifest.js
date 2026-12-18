/**
 * @see https://www.electron.build/configuration/configuration
 */
const electronBuilderConfig = {
    appId: "com.netpad.app",
    productName: "NetPad",
    copyright: "Copyright © 2021 Tareq Imbasher",
    buildVersion: "0.12.0",
    compression: "maximum",
    directories: {
        output: "../../../bin/Desktop"
    },
    extraResources: [
        {
            from: "./bin",
            to: "bin",
            filter: [
                "**/*"
            ]
        }
    ],
    files: [
        "**/*"
    ],
    linux: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        icon: "../../../wwwroot/logo/circle/",
        category: "Development;IDE;Building;Database;TextEditor;",
        // electron.after-install.sh loads it from here, the same place electron-builder 26 puts its own.
        extraResources: [
            {
                from: "../../../electron.apparmor-profile",
                to: "apparmor-profile"
            }
        ],
        desktop: {
            Type: "Application",
            Name: "NetPad",
            Categories: "Development;IDE;Building;Database;TextEditor;",
            StartupNotify: "true",
            StartupWMClass: "netpad",
            Encoding: "UTF-8",
            MimeType: "application/x-netpad"
        },
        target: [
            {
                target: "pacman",
            },
            {
                target: "AppImage",
            },
            {
                target: "deb",
            },
            {
                target: "rpm",
            },
            // {
            //     target: "flatpak",
            // },
            {
                target: "snap",
            },
            {
                target: "zip",
            },
        ]
    },
    mac: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        category: "public.app-category.developer-tools",
        icon: "../../../wwwroot/logo/circle/logo.icns",
        darkModeSupport: true,
        target: [
            {
                target: "zip"
            }
        ]
    },
    win: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        icon: "../../../wwwroot/favicon-256x256.ico",
        target: [
            {
                target: "nsis"
            },
            {
                target: "zip"
            }
        ]
    },
    pacman: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
    },
    appImage: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
    },
    deb: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        // libasound2t64 first: on Ubuntu 24.04 a plain libasound2 can be satisfied by liboss4-salsa-asound2,
        // an OSS emulation library that NetPad cannot start with. Older releases only have the real libasound2.
        depends: ["libnotify4", "libxtst6", "libnss3", "libasound2t64 | libasound2", "libgbm1"],
        afterInstall: "../../../electron.after-install.sh",
        afterRemove: "../../../electron.after-remove.sh"
    },
    rpm: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        afterInstall: "../../../electron.after-install.sh",
        afterRemove: "../../../electron.after-remove.sh"
    },
    flatpak: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
    },
    snap: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
    },
    nsis: {
        artifactName: "${name}-${version}-${os}-${arch}.${ext}",
        oneClick: false,
        allowToChangeInstallationDirectory: true,
    }
}

const electronNetConfig = {
    environment: "Production",
    name: "netpad",
    description: "A cross-platform C# editor and playground.",
    executable: "NetPad.Apps.App",
    author: {
        name: "Tareq Imbasher",
        email: "tareq@meccasoft.com"
    },
    license: "MIT",
    repository: {
        type: "git",
        url: "https://github.com/tareqimbasher/NetPad"
    },
    homepage: "https://github.com/tareqimbasher/NetPad#readme",
    splashscreen: {
        imageFile: "./wwwroot/logo/square/128x128.png"
    },
    singleInstance: true,
    electronPort: 57931,
    cliFlags: [
        "gtk-version=3" // https://www.electronjs.org/docs/latest/breaking-changes#changed-gtk-4-is-default-when-running-gnome
    ],
    build: electronBuilderConfig
};

module.exports = electronNetConfig;
