import {Constructable, IContainer} from "aurelia";

import {
    IEventBus,
    IPaneHostViewStateController,
    IWindowService,
    Pane,
    PaneHost,
    PaneHostOrientation
} from "@application";
import {TogglePaneCommand} from "@application/panes/toggle-pane-command";
import {IPaneManager} from "@application/panes/ipane-manager";

export class PaneManager implements IPaneManager {
    private _paneHosts: PaneHost[] = [];

    constructor(@IContainer private readonly container: IContainer, @IEventBus private readonly eventBus: IEventBus) {
        eventBus.subscribe(TogglePaneCommand, message => this.toggle(message.paneId));
    }

    public get paneHosts(): ReadonlyArray<PaneHost> {
        return this._paneHosts;
    }

    public createPaneHost(orientation: PaneHostOrientation, viewStateController?: IPaneHostViewStateController): PaneHost {
        // Use an empty controller if not provided
        viewStateController ??= {
            expand: (_) => {
            },
            collapse: (_) => {
            },
        };

        const host = new PaneHost(orientation, viewStateController, this.container.get(IWindowService));
        this._paneHosts.push(host);
        return host;
    }

    public addPaneToHost<TPane extends Pane>(paneType: Constructable<TPane>, targetPaneHost: PaneHost): TPane {
        if (!(paneType.prototype instanceof Pane))
            throw new Error("paneType is not a type of Pane");

        let pane: TPane;

        const existing = this.findPaneAndHost(paneType);
        if (existing) {
            pane = existing.pane as TPane;
            existing.paneHost.removePane(pane);
        } else {
            pane = this.container.get(paneType) as TPane;
        }

        targetPaneHost.addPane(pane);

        return pane as TPane;
    }

    public toggle(paneId: string): void {
        const info = this.findPaneAndHost(paneId);
        info?.paneHost.toggle(info.pane);
    }

    public expand(paneId: string): void {
        const info = this.findPaneAndHost(paneId);
        info?.paneHost.expand(info.pane);
    }

    /**
     * Locates a pane and the host it lives in. A pane that is not registered in this window
     * resolves to null, and the calling operation should be a no-op.
     */
    private findPaneAndHost<TPane extends Pane>(paneIdOrType: string | Constructable<TPane>): IPaneInfo | null {
        for (const paneHost of this._paneHosts) {
            const pane = typeof paneIdOrType === "string"
                ? paneHost.getPaneById(paneIdOrType)
                : paneHost.getPane(paneIdOrType);

            if (pane) {
                return {paneHost, pane};
            }
        }

        return null;
    }
}

interface IPaneInfo {
    paneHost: PaneHost;
    pane: Pane;
}
