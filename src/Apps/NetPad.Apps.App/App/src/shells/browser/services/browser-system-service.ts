import {ISystemService} from "@application/system";

export class BrowserSystemService implements ISystemService {
    public openUrlInBrowser(url: string): void {
        window.open(url, "_blank");
    }
}
