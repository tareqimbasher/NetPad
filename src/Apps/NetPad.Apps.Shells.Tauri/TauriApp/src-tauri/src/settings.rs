//! Reads the NetPad settings the shell needs before the backend is running.

use std::path::PathBuf;

use tauri::{AppHandle, Manager};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TitlebarType {
    Integrated,
    Native,
}

impl Default for TitlebarType {
    /// The default same as in the backend.
    fn default() -> Self {
        if cfg!(target_os = "macos") {
            TitlebarType::Native
        } else {
            TitlebarType::Integrated
        }
    }
}

/// The Titlebar setting from NetPad's settings file, or the default when it cannot be read.
pub fn titlebar_type(app_handle: &AppHandle) -> TitlebarType {
    settings_file_path(app_handle)
        .and_then(|path| std::fs::read_to_string(path).ok())
        .and_then(|contents| parse_titlebar_type(&contents))
        .unwrap_or_default()
}

/// Same as `AppDataProvider.SettingsFilePath` in the backend.
fn settings_file_path(app_handle: &AppHandle) -> Option<PathBuf> {
    app_handle
        .path()
        .local_data_dir()
        .ok()
        .map(|dir| dir.join("NetPad").join("settings.json"))
}

fn parse_titlebar_type(settings_file_contents: &str) -> Option<TitlebarType> {
    let settings = serde_json::from_str::<serde_json::Value>(settings_file_contents).ok()?;
    let value = settings.pointer("/appearance/titlebar/type")?.as_str()?;

    if value.eq_ignore_ascii_case("Native") {
        Some(TitlebarType::Native)
    } else if value.eq_ignore_ascii_case("Integrated") {
        Some(TitlebarType::Integrated)
    } else {
        None
    }
}

#[cfg(test)]
mod tests {
    use super::{parse_titlebar_type, TitlebarType};

    #[test]
    fn native_titlebar_is_read() {
        let contents = r#"{
            "version": 1,
            "appearance": {
                "titlebar": {
                    "type": "Native", "windowControlsPosition": "Right", "mainMenuVisibility": "AlwaysVisible"
                }
            }
        }"#;

        assert_eq!(parse_titlebar_type(contents), Some(TitlebarType::Native));
    }

    #[test]
    fn integrated_titlebar_is_read() {
        let contents = r#"{ "appearance": { "titlebar": { "type": "Integrated" } } }"#;

        assert_eq!(
            parse_titlebar_type(contents),
            Some(TitlebarType::Integrated)
        );
    }

    #[test]
    fn titlebar_type_is_read_regardless_of_case() {
        let contents = r#"{ "appearance": { "titlebar": { "type": "native" } } }"#;

        assert_eq!(parse_titlebar_type(contents), Some(TitlebarType::Native));
    }

    #[test]
    fn titlebar_type_is_read_from_a_file_that_predates_versioning() {
        let contents = r#"{
            "version": "1.0",
            "appearance": {
                "theme": "Dark",
                "iconTheme": "Default",
                "showScriptRunStatusIndicatorInScriptsList": true,
                "titlebar": { "type": "Native", "windowControlsPosition": "Left" }
            }
        }"#;

        assert_eq!(parse_titlebar_type(contents), Some(TitlebarType::Native));
    }

    #[test]
    fn unknown_titlebar_type_is_not_read() {
        let contents = r#"{ "appearance": { "titlebar": { "type": "Floating" } } }"#;

        assert_eq!(parse_titlebar_type(contents), None);
    }

    #[test]
    fn titlebar_type_that_is_not_a_string_is_not_read() {
        let contents = r#"{ "appearance": { "titlebar": { "type": 1 } } }"#;

        assert_eq!(parse_titlebar_type(contents), None);
    }

    #[test]
    fn settings_without_a_titlebar_have_no_titlebar_type() {
        assert_eq!(parse_titlebar_type(r#"{ "appearance": {} }"#), None);
        assert_eq!(parse_titlebar_type(r#"{ "editor": {} }"#), None);
    }

    #[test]
    fn empty_settings_file_has_no_titlebar_type() {
        assert_eq!(parse_titlebar_type(""), None);
    }

    #[test]
    fn invalid_settings_file_has_no_titlebar_type() {
        assert_eq!(parse_titlebar_type(r#"{ "appearance": "#), None);
    }
}
