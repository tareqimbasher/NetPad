import {Constructable} from "aurelia";

import {DataConnection, MsSqlServerDatabaseConnection, SQLiteDatabaseConnection} from "@application";
import {ShellType} from "@application/windowing/shell-type";
import {WindowParams} from "@application/windowing/window-params";

import {AuthComponent,ConnectionDatabaseComponent} from "@windows/data-connection/connection-views/components";
import {CommonServices,DataConnectionView} from "@windows/data-connection/connection-views";

export class SqliteView extends DataConnectionView<SQLiteDatabaseConnection> {
    constructor(connection: DataConnection | undefined, commonServices: CommonServices) {
        super(SQLiteDatabaseConnection, connection);

        this.components = [
            new ConnectionDatabaseComponent(this.connection, commonServices, {
                // Until we implement a way to select a SQLite file from user's machine from the browser and be able
                // to get its full path, this option will not be available to browser shell.
                allowSelectDatabaseFile: WindowParams.shell !== ShellType.Browser
            }),
            new AuthComponent(this.connection, commonServices, true),
        ];
    }

    protected override createNewConnection(ctor: Constructable<MsSqlServerDatabaseConnection>, from?: DataConnection): SQLiteDatabaseConnection {
        const connection = super.createNewConnection(ctor, from);

        connection.host = undefined;

        return connection;
    }
}
