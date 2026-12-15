# Concepts

## Shell

A shell is a container where the SPA is rendered within. There are 3 types of shells:

1. **Web Browser:** SPA is inside a regular web browser.
2. **Electron:** SPA is loaded inside an Electron window.
3. **Tauri:** SPA is loaded inside a Tauri window.

The shell is responsible for native-platform features like native menus, window management (create,
minimize, maximize...etc.), desktop notifications, taskbar functions...etc.

NetPad abstracts interactions with the shell. The `/shells` folder contains the implementations of
these abstractions for all 3 shells.

## Windows

A window is an application entry point. When a physical window is created/opened, we need to know
which part of the SPA app should be rendered. For example, the "page" that is rendered when the Main
window is opened is different that the "page" that is rendered the Settings window is opened.

The `/windows` folder contains all the windows that make up the application. Each window in this
folder is an application entry-point, and can be thought of as its own "mini-app". When a physical
window is opened, `main.ts` runs first which will then run the proper `windows/*/window.ts` file
that corresponds to the requested window.

For example, when a physical window is opened for "Settings," `main.ts` will run the file
`/windows/settings/window.ts`. But when the "Main" window is opened, `main.ts` will run the file
`/windows/main/window.ts`.

# Startup

When a physical window is opened `main.ts` is always the first file that runs. It will read the URL
which will tell it which shell and which window was requested. Using this information, it will:

1. Configure and bootstrap the app for the requested shell (ie. use the implementation that
   corresponds to the requested shell: Electron, Tauri, Web) by calling the proper
   `/shells/*/*-shell.ts` file.
2. Then configure and bootstrap the requested window (entry-point) by calling the proper
   `/windows/*/window.ts` file.

# Dependency Registration

Dependencies are registered in multiple places:

1. First, dependencies that are common to all shells and windows (entire app) are registered in
   `main.ts`.
2. Then, dependencies that are shell-specific are registered inside `/shells/*/*-shell.ts` files.
3. Finally, dependencies that the window-specific ("mini-app" specific) are registered inside
   `/windows/*/window.ts` files.

# Folders

- `core/@application`: contains app-specific re-usable code used throughout the entire application.
  This includes things like components, services, API client code...etc
- `core/@common`: contains generic re-usable code that is not app or framework specific.
- `core/@plugins`: contains NetPad plugins
- `shells`: contains implementations for each of the 3 shells.
- `styles`: contains all app-wide CSS styles.
- `windows`: contains all windows that make up the application.

# Layering

Dependencies flow in one direction: `windows` → `shells` → `core/@application` → `core/@common`.
Concretely:

- `core/@common` must not import from `core/@application` or `core/@plugins` (it is generic and
  app-agnostic). Code that needs app knowledge either takes it as a parameter or belongs in
  `core/@application`.
- `core` must not import from `shells` or `windows` (it is shell- and window-agnostic; depend on an
  abstraction like `IShell` or `IWindowService` instead).
- `shells` must not import from `windows` (a shell hosts any window).
- A window must not import from another window; shared code belongs in `core/@application`.
  **Exception:** the floating pane windows (`windows/output`, `windows/code`) are satellites of the
  main window and may import the panes they detach (`windows/main/panes`).

These rules are enforced by the `import/no-restricted-paths` ESLint rule (see `.eslintrc.json`),
which covers dynamic `import()` as well as static imports.

# Imports

## Module specifiers

Never reach across a folder boundary with a relative path (`../../../../src/windows/...`).
Four resolvers are kept in sync so that non-relative, root-anchored specifiers work everywhere:
`tsconfig.json` (`baseUrl` + `paths`), `webpack.config.js` (`resolve.modules` + `resolve.alias`),
`.eslintrc.json` (`import/resolver`, both `node.moduleDirectory` and `typescript`) and
`package.json` (`jest.modulePaths` + `jest.moduleNameMapper`). Change one, change all four.

- `@common`, `@common/*` and `@application`, `@application/*` for `core/@common` and
  `core/@application`.
- `@windows/*`, `@shells/*`, `@plugins/*` for `windows`, `shells` and `core/@plugins`.
- `@styles/*` for stylesheets, in `.ts` and in `.scss` alike. That folder is literally named
  `src/@styles`, the same trick as `@common` and `@application`: Sass resolves `@use` through its
  own `loadPaths` and ignores webpack aliases entirely, so an alias would have worked in
  TypeScript and failed in every stylesheet. A real directory under a load path works in both.
- `@stubs/*`, `@dev/*`, `@root/*` reach test stubs, the dev playground and the app root.
- Relative paths (`./x`, `../x`) only *within* a folder, for a genuine sibling or parent.

The `@` aliases are declared in all four resolvers, and ESLint reads them through
`eslint-import-resolver-typescript`. That part is not optional: ESLint's node resolver cannot
resolve an alias by itself, and an import it cannot resolve is an import that
`import/no-restricted-paths` silently stops checking. If the TypeScript resolver is ever removed,
the layering rules above quietly stop covering every aliased import.

## Folder barrels

A folder may expose an `index.ts` re-exporting its modules, so callers import `@windows/settings`
rather than `@windows/settings/settings-changes`. 75 folders have one. The set was not chosen by
taste: it was derived, because two separate failure modes make a careless barrel break the app.

**1. Cycles.** A barrel re-exports every module in its folder, so a module that reaches its own
folder's barrel, directly or through a chain, is in a cycle. `extends` clauses and decorators are
evaluated at class-definition time, unlike method bodies, so they resolve to `undefined`:

    TypeError: Class extends value undefined is not a constructor or null
    TypeError: decorator is not a function

The second is Aurelia's DI failing, i.e. the app does not boot. Barrelling all 118 folders produced
exactly this and took down 17 suites. Note the production build compiled successfully throughout, so
a green build is not evidence.

Four cycles already exist at file level, mostly around the `@application` root barrel, and are
harmless because those bindings are only read inside function bodies. The test is therefore whether
a barrel puts *new* modules into a cycle, not whether any cycle exists. 40 of 113 candidate folders
failed that test and have no barrel.

**2. Templates.** Aurelia pairs `foo.ts` with `foo.html` by filename, with no import, and
`@aurelia/ts-jest` then looks for a `foo.html.ts` that does not exist. A barrel reaching a templated
component therefore kills every suite whose graph touches it. This cannot be predicted from the
graph, since the pairing is implicit, so the remaining folders were confirmed by running the suite.
Three more were dropped that way.

Two consequences worth keeping:

- **Never import your own folder's barrel from inside that folder.** There is no non-cyclic way to
  write a same-folder import as a folder-level one, so files inside a barrelled folder import their
  siblings by file. That is why you will see three-segment imports inside a folder that has a barrel.
- **Tests import the module under test by file, never through a barrel.** This was measured too:
  pointing the specs at barrels broke 6 suites with `Cannot read properties of undefined`, another
  eager-evaluation cycle, and stubbing `.html` did not help because the cause is not templates. A
  test's graph is narrow, so a barrel widens it much further than the same import does from `src`.
  A unit test naming its unit is the better practice regardless.

A barrel generated from a folder listing will also silently overwrite a curated one -
`core/@common/index.ts` re-exports its subfolders, which a per-folder generator does not - and must
skip `.d.ts` files, which are not modules.

## Grouping

Imports are grouped outermost dependency first, with a blank line between groups:

1. Framework core: `aurelia`, `@aurelia/*`
2. Third party: `@microsoft/signalr`, `monaco-editor`, `bootstrap`, ...
3. UI kit: `@application/ui/*` (includes icons, `@application/ui/np-icon`)
4. Shared app code: `@common/*` and `@application/*` (one group; order within it is not enforced)
5. Feature code: `windows/*`, `shells/*`
6. Relative: `../*`, `./*`
7. Types

Enforced by `import/order` in `.eslintrc.json`, and autofixable with `npm run lint:js -- --fix`.
Relative imports (`../*`, `./*`) are a single group, not two. `import/no-duplicates` merges two
imports of the same module into one.
It is currently a **warning**, but `src`, `test` and `dev` are all clean, so it can be raised to
`"error"` to keep them that way.

## Class members

Aurelia components are classes, so the ordering runs from injected/external to component-specific:

1. Static and `const` members, then component-local types
2. Constructor-injected dependencies
3. `@bindable` properties
4. Plain fields and observable state
5. Computed `get` accessors
6. Methods and event handlers
7. Lifecycle hooks last (`binding`, `attached`, `detaching`, `dispose`)

## Style

Prefer the concise form when a branch or arrow body is a single statement:

```ts
if (!this.isValid) return;
const activeItems = () => this.items.filter(i => i.isActive);
```

Use a block only for multiple statements.
