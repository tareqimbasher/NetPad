import {ILogger} from "aurelia";
import {currentOs, Util, WithDisposables} from "@common";
import {IBackgroundService} from "@application";
import {IMainMenuService} from "@application/main-menu/imain-menu-service";
import {IMenuItem} from "@application/main-menu/imenu-item";
import {Menu, MenuItemOptions, PredefinedMenuItemOptions, Submenu, SubmenuOptions} from "@tauri-apps/api/menu"
import {Window} from "@tauri-apps/api/window"
import {MenuItem} from "@tauri-apps/api/menu/menuItem";
import {PredefinedMenuItem} from "@tauri-apps/api/menu/predefinedMenuItem";

/**
 * Manages the Tauri main menu.
 */
export class NativeMainMenuEventHandler extends WithDisposables implements IBackgroundService {
    private readonly logger: ILogger;

    private readonly rebuildMenu = Util.debounceAsync(this, async () => {
        try {
            await this.buildAndSetMenu();
        } catch (err) {
            this.logger.error("Failed to build and set native menu:", err);
        }
    }, 150, true);

    constructor(
        @IMainMenuService private readonly mainMenuService: IMainMenuService,
        @ILogger logger: ILogger) {
        super();
        this.logger = logger.scopeTo(nameof(NativeMainMenuEventHandler));
    }

    public async start(): Promise<void> {
        if (!this.mainMenuService) {
            return Promise.resolve();
        }

        this.addDisposable(this.mainMenuService.onChanged(() => this.rebuildMenu()));

        try {
            await this.mainMenuService.initialized;
        } catch (err) {
            this.logger.error("Main menu initial hydration failed; building native menu anyway:", err);
        }

        this.rebuildMenu();
    }

    private async buildAndSetMenu(): Promise<void> {
        const isMac = currentOs === "macos";

        const appMenuItems = new Map<string, IMenuItem>();
        for (const top of this.mainMenuService!.items) {
            if (top.menuItems && top.menuItems.length > 0) {
                for (const child of top.menuItems) {
                    if (child.id) appMenuItems.set(child.id, child);
                }
            } else if (top.id) {
                appMenuItems.set(top.id, top);
            }
        }

        const menu = await Menu.new({
            items: [
                isMac ? await Submenu.new({
                    text: "NetPad",
                    items: [
                        await PredefinedMenuItem.new({
                            item: {
                                About: {
                                    name: "NetPad",
                                    authors: ["Tareq Imbasher"],
                                    copyright: "Copyright (C) 2022 Tareq Imbasher",
                                    website: "https://netpad.dev",
                                }
                            }
                        }),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await PredefinedMenuItem.new({item: "Services"}),
                        await PredefinedMenuItem.new({item: "Hide"}),
                        await PredefinedMenuItem.new({item: "HideOthers"}),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await PredefinedMenuItem.new({item: "Quit"}),
                    ]
                }) : undefined!,
                await Submenu.new({
                    id: "file",
                    text: "File",
                    items: [
                        await this.fromAppMenuItem(appMenuItems, "file.new"),
                        await this.fromAppMenuItem(appMenuItems, "file.open"),
                        await this.fromAppMenuItem(appMenuItems, "file.openRecent"),
                        await this.fromAppMenuItem(appMenuItems, "file.goToScript"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "file.save"),
                        await this.fromAppMenuItem(appMenuItems, "file.saveAs"),
                        await this.fromAppMenuItem(appMenuItems, "file.saveAll"),
                        await this.fromAppMenuItem(appMenuItems, "file.properties"),
                        await this.fromAppMenuItem(appMenuItems, "file.close"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "file.settings"),
                        // The predefined Quit item is not supported on GTK and shows disabled there.
                        isMac ? undefined : await this.fromAppMenuItem(appMenuItems, "file.exit")
                    ].filter(x => x).map(x => x!)
                }),
                await Submenu.new({
                    id: "edit",
                    text: "Edit",
                    items: [
                        await this.fromAppMenuItem(appMenuItems, "edit.undo"),
                        await this.fromAppMenuItem(appMenuItems, "edit.redo"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        ...!isMac ? [] : [
                            await PredefinedMenuItem.new({item: "Cut"}),
                            await PredefinedMenuItem.new({item: "Copy"}),
                            await PredefinedMenuItem.new({item: "Paste"}),
                            await PredefinedMenuItem.new({item: "Separator"}),
                        ],
                        await this.fromAppMenuItem(appMenuItems, "edit.selectAll"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "edit.find"),
                        await this.fromAppMenuItem(appMenuItems, "edit.replace"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToUpperOrLowerCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToUpperCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToLowerCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToTitleCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToCamelCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToKebabCase"),
                        await this.fromAppMenuItem(appMenuItems, "edit.transformToSnakeCase"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "edit.toggleLineComment"),
                        await this.fromAppMenuItem(appMenuItems, "edit.toggleBlockComment"),
                    ].filter(x => x).map(x => x!)
                }),
                await Submenu.new({
                    id: "view",
                    text: "View",
                    items: [
                        await this.fromAppMenuItem(appMenuItems, "view.explorer"),
                        await this.fromAppMenuItem(appMenuItems, "view.output"),
                        await this.fromAppMenuItem(appMenuItems, "view.code"),
                        await this.fromAppMenuItem(appMenuItems, "view.namespaces"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "view.reload"),
                        await this.fromAppMenuItem(appMenuItems, "view.toggleDeveloperTools"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "view.zoomIn"),
                        await this.fromAppMenuItem(appMenuItems, "view.zoomOut"),
                        await this.fromAppMenuItem(appMenuItems, "view.resetZoom"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "view.toggleFullScreen"),
                    ].filter(x => x).map(x => x!)
                }),
                await Submenu.new({
                    id: "tools",
                    text: "Tools",
                    items: [
                        await this.fromAppMenuItem(appMenuItems, "tools.dependencyCheck"),
                        await this.fromAppMenuItem(appMenuItems, "tools.stopRunningScripts"),
                        await this.fromAppMenuItem(appMenuItems, "tools.stopScriptHosts"),
                    ].filter(x => x).map(x => x!)
                }),
                await Submenu.new({
                    id: "help",
                    text: "Help",
                    items: [
                        await this.fromAppMenuItem(appMenuItems, "help.quickStart"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "help.wiki"),
                        await this.fromAppMenuItem(appMenuItems, "help.github"),
                        await this.fromAppMenuItem(appMenuItems, "help.searchIssues"),
                        await PredefinedMenuItem.new({item: "Separator"}),
                        await this.fromAppMenuItem(appMenuItems, "help.checkForUpdates"),
                        await this.fromAppMenuItem(appMenuItems, "help.about"),
                    ].filter(x => x).map(x => x!)
                })
            ].filter(x => x)
        });

        if (isMac) {
            await menu.setAsAppMenu();
        } else {
            await menu.setAsWindowMenu(Window.getCurrent());
        }
    }

    public stop(): void {
        this.dispose();
    }

    private async fromAppMenuItem(appMenuItems: Map<string, IMenuItem>, id: string): Promise<Submenu | MenuItem | PredefinedMenuItem | undefined> {
        const menuItem = appMenuItems.get(id);

        if (!menuItem) {
            this.logger.error("Could not find menu item with id: ", id);
            return undefined;
        }

        if (menuItem.isDivider) {
            return await PredefinedMenuItem.new(<PredefinedMenuItemOptions>{
                item: "Separator"
            });
        } else if (menuItem.menuItems) {
            return await this.buildSubmenu(menuItem);
        } else {
            return await MenuItem.new(<MenuItemOptions>{
                id: menuItem.id,
                text: menuItem.text,
                accelerator: menuItem.accelerator,
                action: () => this.select(menuItem)
            });
        }
    }

    private async buildSubmenu(parent: IMenuItem): Promise<Submenu> {
        const items: (Submenu | MenuItem | PredefinedMenuItem)[] = [];

        for (const child of parent.menuItems ?? []) {
            if (child.isDivider) {
                items.push(await PredefinedMenuItem.new({item: "Separator"}));
            } else if (child.menuItems) {
                items.push(await this.buildSubmenu(child));
            } else {
                items.push(await MenuItem.new(<MenuItemOptions>{
                    id: child.id,
                    text: child.text ?? "",
                    accelerator: child.accelerator,
                    action: () => this.select(child)
                }));
            }
        }

        return await Submenu.new(<SubmenuOptions>{
            id: parent.id,
            text: parent.text ?? "",
            enabled: !parent.disabled,
            items
        });
    }

    private select(menuItem: IMenuItem) {
        void this.mainMenuService.clickMenuItem(menuItem);
    }
}
