import {bindable} from "aurelia";

/**
 * One labelled setting: its name and explanation on the left, the control that changes it on the
 * right. Wraps the `setting-row` markup that the settings window and several dialogs repeat.
 *
 * The title and description take plain strings, which covers most rows. A row whose description
 * needs markup or a binding projects into the `description` slot instead, and the string is then
 * unused:
 *
 * ```html
 * <np-setting-row label="Runtime">
 *     <span au-slot="description">Running on <code>v${version}</code></span>
 *     <button>Check for updates</button>
 * </np-setting-row>
 * ```
 */
export class NpSettingRow {
    /** The setting's name. Ignored when the `title` slot is projected. */
    @bindable public label?: string;

    /** What the setting does. Ignored when the `description` slot is projected. */
    @bindable public description?: string;

    // The `info` slot takes anything that belongs under the description, in the left column.

    /** Gives the control column the extra width that a wide control needs. */
    @bindable public wide?: boolean;
}
