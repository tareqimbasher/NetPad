import {PLATFORM} from "aurelia";

import {createFixture, setPlatform} from "@aurelia/testing";

import {NpSettingRow} from "@application/ui/setting-row/np-setting-row";

jest.mock("@application/ui/setting-row/np-setting-row.html", () => ({
    name: "np-setting-row",
    template: (jest.requireActual("node:fs") as typeof import("node:fs")).readFileSync(
        `${process.cwd()}/src/core/@application/ui/setting-row/np-setting-row.html`, "utf8"),
}));

setPlatform(PLATFORM);

describe("np-setting-row", () => {
    const render = async (template: string) => {
        const fixture = createFixture(template, class { }, [NpSettingRow]);
        await fixture.started;
        return fixture;
    };

    it("puts setting-row on the host, so the stylesheet's child selectors match", async () => {
        const {appHost, stop} = await render(`<np-setting-row label="Max depth"></np-setting-row>`);
        const host = appHost.querySelector("np-setting-row")!;

        expect(host.classList.contains("setting-row")).toBe(true);
        expect(host.querySelector(":scope > .setting-info")).not.toBeNull();
        expect(host.querySelector(":scope > .setting-control")).not.toBeNull();

        await stop(true);
    });

    it("renders the label and description", async () => {
        const {appHost, stop} = await render(
            `<np-setting-row label="Max depth" description="How deep to serialize."></np-setting-row>`);

        expect(appHost.querySelector(".setting-title")!.textContent!.trim()).toBe("Max depth");
        expect(appHost.querySelector(".setting-description")!.textContent!.trim())
            .toBe("How deep to serialize.");

        await stop(true);
    });

    it("leaves the description empty when none is given, so the :empty rule can hide it", async () => {
        const {appHost, stop} = await render(`<np-setting-row label="Text wrap"></np-setting-row>`);

        expect(appHost.querySelector(".setting-description")!.textContent!.trim()).toBe("");

        await stop(true);
    });

    it("projects the control into the control column", async () => {
        const {appHost, stop} = await render(
            `<np-setting-row label="Text wrap"><input type="checkbox" class="toggle-switch"></np-setting-row>`);

        expect(appHost.querySelector(".setting-control > input.toggle-switch")).not.toBeNull();

        await stop(true);
    });

    it("widens the control column only when asked", async () => {
        const plain = await render(`<np-setting-row label="A"></np-setting-row>`);
        expect(plain.appHost.querySelector(".setting-control")!.className)
            .not.toContain("setting-control-wide");
        await plain.stop(true);

        const wide = await render(`<np-setting-row label="A" wide.bind="true"></np-setting-row>`);
        expect(wide.appHost.querySelector(".setting-control")!.className)
            .toContain("setting-control-wide");
        await wide.stop(true);
    });

    it("lets a projected description carry markup, overriding the string", async () => {
        const {appHost, stop} = await render(
            `<np-setting-row label="Runtime" description="ignored">
                 <span au-slot="description">Running on <code>v1.2</code></span>
             </np-setting-row>`);
        const description = appHost.querySelector(".setting-description")!;

        expect(description.querySelector("code")!.textContent).toBe("v1.2");
        expect(description.textContent).not.toContain("ignored");

        await stop(true);
    });

    it("renders extra info-column content after the description", async () => {
        const {appHost, stop} = await render(
            `<np-setting-row label="Package cache" description="Packages live here.">
                 <div au-slot="info" class="cache-summary">12 packages</div>
             </np-setting-row>`);
        const info = appHost.querySelector(".setting-info")!;

        expect(info.querySelector(".cache-summary")!.textContent).toBe("12 packages");
        expect(info.querySelector(".setting-description")!.nextElementSibling!.className)
            .toContain("cache-summary");

        await stop(true);
    });
});
