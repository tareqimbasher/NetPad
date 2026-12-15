import {DotNetFrameworkVersion} from "@application/api";

/** The name users know a .NET version by, for example ".NET 10" for DotNet10. */
export function dotNetVersionLabel(version: DotNetFrameworkVersion): string {
    return `.NET ${version.replace("DotNet", "")}`;
}
