import {DatabaseServerConnection} from "@application";

import {DataConnectionViewModel} from "@windows/main/panes/explorer/data-connections/data-connection-view-model";

export class DatabaseServerViewModel {
    public expanded = false;
    public connections: DataConnectionViewModel[] = [];

    constructor(public server: DatabaseServerConnection) {
    }

    public toggleExpand() {
        this.expanded = !this.expanded;
    }
}
