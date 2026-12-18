#!/bin/bash

# Removes the "netpad" command (/usr/bin/netpad) and the AppArmor profile when the deb or rpm
# is uninstalled. Used instead of electron-builder's own script, which gives update-alternatives
# the wrong path (the rpm uninstall then reports an error) and knows nothing about the profile.

# The package manager also runs this script during an upgrade, after the new version is
# installed. NetPad is still there in that case, so the command and the profile must stay.
if [ ! -e '/opt/${sanitizedProductName}/${executable}' ]; then
    if type update-alternatives >/dev/null 2>&1; then
        update-alternatives --remove '${executable}' '/opt/${sanitizedProductName}/${executable}' || true
    fi

    # Delete the command if it is still there and now points to nothing.
    if [ -L '/usr/bin/${executable}' ] && [ ! -e '/usr/bin/${executable}' ]; then
        rm -f '/usr/bin/${executable}'
    fi

    APPARMOR_PROFILE='/etc/apparmor.d/${executable}'
    if [ -f "$APPARMOR_PROFILE" ]; then
        # Unload it as well, or the running system keeps the profile until the next restart.
        if apparmor_status --enabled >/dev/null 2>&1 && ! { [ -x '/usr/bin/ischroot' ] && /usr/bin/ischroot; }; then
            apparmor_parser --remove "$APPARMOR_PROFILE" || true
        fi
        rm -f "$APPARMOR_PROFILE"
    fi
fi
