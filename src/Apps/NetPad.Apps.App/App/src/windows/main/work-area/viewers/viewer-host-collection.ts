import {ViewerHost} from "@windows/main/work-area/viewers/viewer-host";
import {ViewableObject} from "@windows/main/work-area/viewers/viewable-object";

export class ViewerHostCollection {
    private _items: ViewerHost[] = [];
    private _active?: ViewerHost | null;

    public get items(): ReadonlyArray<ViewerHost> {
        return this._items;
    }

    public get active(): ViewerHost | undefined | null {
        return this._active;
    }

    public add(viewerHost: ViewerHost) {
        if (this._items.some(x => x.id == viewerHost.id)) {
            throw new Error(`A ${nameof(ViewerHost)} with ID '${viewerHost.id}' already exists`);
        }

        const position = this._items.length;
        viewerHost.order = position;
        viewerHost.name = position === 0 ? "main" : `split-${position}`;
        this._items.push(viewerHost);
    }

    public async activate(viewerHost: ViewerHost | null) {
        this._active = viewerHost;
        await viewerHost?.activeViewable?.activate(viewerHost);
    }

    public findViewable(viewableId: string): { viewable: ViewableObject, host: ViewerHost } | undefined {
        for (const host of this._items) {
            const viewable = host.find(viewableId);
            if (viewable)
                return {viewable, host};
        }

        return undefined;
    }
}
