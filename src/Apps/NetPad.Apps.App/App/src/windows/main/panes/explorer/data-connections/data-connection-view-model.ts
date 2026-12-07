import {
    DatabaseStructure,
    DataConnection,
    DotNetFrameworkVersion,
    dotNetVersionLabel,
    errorMessageOf,
    IDataConnectionService
} from "@application";

export class DataConnectionViewModel {
    public loadingResources = false;
    public loadingStructure = false
    public expanded = false;
    public structure?: DatabaseStructure;
    public error: string | undefined | null;

    private schemaValidationRunning = false;
    private resourcesSetupStageDescription: string | null = null;
    private scaffoldingFor: DotNetFrameworkVersion | null = null;
    private structureLoadIsOutOfDate = false;

    constructor(public connection: DataConnection, private readonly dataConnectionService: IDataConnectionService) {
    }

    /** A lone schema should not add a tree level of its own, its tables hang off the connection itself. */
    public get hasMultipleSchemas(): boolean {
        return (this.structure?.schemas.length ?? 0) > 1;
    }

    /**
     * A short label reflecting the current load status. {@link loadingDescription} carries the full phrase.
     */
    public get loadingLabel(): string | null {
        if (this.loadingResources) {
            return this.scaffoldingFor ? `Scaffolding ${dotNetVersionLabel(this.scaffoldingFor)}` : "Scaffolding";
        }

        if (this.schemaValidationRunning) {
            return "Validating";
        }

        return this.loadingStructure ? "Loading" : null;
    }

    public get loadingDescription(): string | null {
        if (this.loadingResources) {
            const stage = this.resourcesSetupStageDescription ?? "Scaffolding database resources...";
            return this.scaffoldingFor ? DataConnectionViewModel.withVersion(stage, this.scaffoldingFor) : stage;
        }

        if (this.schemaValidationRunning) {
            return "Validating schema...";
        }

        return this.loadingStructure ? "Loading database structure..." : null;
    }

    public toggleExpand() {
        this.expanded = !this.expanded;

        if (this.expanded && !this.structure) {
            this.getDatabaseStructure();
        }
    }

    public async refresh() {
        await this.dataConnectionService.refresh(this.connection.id);
    }

    public getDatabaseStructure() {
        if (this.loadingStructure) return;

        this.loadingStructure = true;
        this.structureLoadIsOutOfDate = false;
        this.error = null;

        this.dataConnectionService.getDatabaseStructure(this.connection.id)
            .then(structure => {
                if (!this.structureLoadIsOutOfDate) this.structure = structure;
            })
            .catch((err) => {
                if (!this.structureLoadIsOutOfDate) {
                    this.error = errorMessageOf(err, "Couldn't load the database structure.");
                }
            })
            .finally(() => {
                this.loadingStructure = false;

                if (this.structureLoadIsOutOfDate && this.expanded) {
                    this.getDatabaseStructure();
                }
            });
    }

    public resourcesAreLoading(targetFrameworkVersion: DotNetFrameworkVersion) {
        this.loadingResources = true;
        this.resourcesSetupStageDescription = null;
        this.scaffoldingFor = targetFrameworkVersion;
    }

    public resourcesSetupStageStarted(stageDescription: string, targetFrameworkVersion: DotNetFrameworkVersion) {
        this.resourcesSetupStageDescription = stageDescription;
        this.scaffoldingFor = targetFrameworkVersion;
    }

    public resourcesInvalidated() {
        this.structure = undefined;
        this.error = null;

        if (this.loadingStructure) {
            this.structureLoadIsOutOfDate = true;
        } else if (this.expanded) {
            this.getDatabaseStructure();
        }
    }

    public resourcesCompletedLoading() {
        this.loadingResources = false;
        this.resourcesSetupStageDescription = null;
        this.scaffoldingFor = null;
        this.error = null;

        // If structure was previously fetched and resources were renewed, fetch it again
        if (this.structure) {
            this.getDatabaseStructure();
        }
    }

    public resourcesFailedLoading(error: string | undefined) {
        this.loadingResources = false;
        this.resourcesSetupStageDescription = null;
        this.scaffoldingFor = null;
        this.error = error || "Error";
    }

    public schemaValidationStarted() {
        this.schemaValidationRunning = true;
    }

    public schemaValidationCompleted() {
        this.schemaValidationRunning = false;
    }

    /** Turns "Scaffolding database..." into "Scaffolding database for .NET 10...". */
    private static withVersion(stageDescription: string, version: DotNetFrameworkVersion): string {
        const stage = stageDescription.replace(/\.{3}$/, "");
        return `${stage} for ${dotNetVersionLabel(version)}...`;
    }
}
