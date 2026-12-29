import {DataConnection, OracleDatabaseConnection} from "@application";

import {AuthComponent,ConnectionDatabaseComponent,HostAndPortComponent} from "@windows/data-connection/connection-views/components";
import {CommonServices,DataConnectionView} from "@windows/data-connection/connection-views";

export class OracleView extends DataConnectionView<OracleDatabaseConnection> {
    constructor(connection: DataConnection | undefined, commonServices: CommonServices) {
        super(OracleDatabaseConnection, connection);

        this.components = [
            new HostAndPortComponent(this.connection),
            new AuthComponent(this.connection, commonServices),
            new ConnectionDatabaseComponent(
                this.connection,
                commonServices,
                undefined,
                {
                    enabled: true,
                    requirementsToLoadAreMet: () => this.components.slice(0, 2).every(c => !c.validationError)
                }
            )
        ]
    }
}
