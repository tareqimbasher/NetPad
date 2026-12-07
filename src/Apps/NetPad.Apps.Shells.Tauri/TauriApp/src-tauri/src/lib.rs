mod commands;
mod dotnet_server_manager;
mod errors;
mod settings;
mod startup;
mod windows;

use std::sync::Mutex;

use tauri::{Manager, State, WindowEvent};
use tauri_plugin_log::{Target, TargetKind};
use tauri_plugin_window_state::StateFlags;

use crate::commands::{create_window_command, toggle_devtools};
use crate::dotnet_server_manager::{DotNetServerManager, DotNetServerManagerState};
use crate::errors::Result;
use crate::windows::{create_main_window, create_window, WindowCreationOptions, MAIN_WINDOW_LABEL};

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() -> Result<()> {
    errors::init()?;

    let server_manager_state = DotNetServerManagerState {
        server_manager_mutex: Mutex::new(DotNetServerManager::default()),
    };

    tauri::Builder::default()
        .plugin(
            tauri_plugin_log::Builder::new()
                .clear_targets()
                .target(Target::new(TargetKind::Stdout))
                .build(),
        )
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_opener::init())
        .plugin(
            tauri_plugin_window_state::Builder::default()
                .with_filter(|label| label == MAIN_WINDOW_LABEL)
                // The main window's decorations follow the Titlebar setting not restored from a previou session.
                .with_state_flags(StateFlags::all() - StateFlags::DECORATIONS)
                .build(),
        )
        .manage(server_manager_state)
        .setup(move |app| {
            if cfg!(not(debug_assertions)) {
                startup::start_backend_and_navigate(app);
            }

            create_main_window(app.handle())?;

            Ok(())
        })
        .on_window_event(move |window, event| {
            // Stop .NET app and close any other open windows when main window is closed
            if let WindowEvent::Destroyed = event {
                if window.label() == MAIN_WINDOW_LABEL {
                    // dev builds run the backend separately so keep it running.
                    if cfg!(not(debug_assertions)) {
                        let state: State<DotNetServerManagerState> = window.state();
                        state
                            .server_manager_mutex
                            .lock()
                            .unwrap()
                            .terminate_backend()
                            .expect(
                                "Failed to terminate .NET server on 'main' window destroyed event",
                            );
                    }

                    window.app_handle().exit(0);
                }
            }
        })
        .invoke_handler(tauri::generate_handler![
            create_window_command,
            toggle_devtools,
        ])
        .run(tauri::generate_context!())?;

    Ok(())
}
