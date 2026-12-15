/* eslint-disable @typescript-eslint/no-var-requires */
const path = require("path");
const Dotenv = require("dotenv-webpack");
const HtmlWebpackPlugin = require("html-webpack-plugin");
const TerserPlugin = require("terser-webpack-plugin");
const {BundleAnalyzerPlugin} = require("webpack-bundle-analyzer");
const MonacoWebpackPlugin = require("monaco-editor-webpack-plugin");
const postcssLayer = require("./postcss-layer");
/* eslint-enable @typescript-eslint/no-var-requires */

const cssLoader = "css-loader";

const sassLoader = {
    loader: "sass-loader",
    options: {
        api: "modern", // switch off the legacy API
        sassOptions: {
            loadPaths: ["node_modules", "src"],
            quietDeps: true,
        }
    }
};

const postcssLoader = {
    loader: "postcss-loader",
    options: {
        postcssOptions: {
            plugins: [
                "autoprefixer",
                // The app's styles go in a layer named "app", so the user's unlayered custom CSS overrides them at
                // any specificity. Monaco's CSS under node_modules and the app's rules that restyle Monaco stay out:
                // Monaco injects unlayered rules at runtime, which would beat any layered rule. Libraries our own
                // stylesheets import, like Bootstrap, land inside the layer.
                postcssLayer({
                    name: "app",
                    exclude: [/[\\/]node_modules[\\/]/, /[\\/]text-editor-monaco\.scss$/]
                })
            ]
        }
    }
};

module.exports = function (env, {analyze}) {
    const production = env.production || process.env.NODE_ENV === "production";
    const environment = production ? "production" : "development";
    const target = env.target || "electron";

    console.log("Build info:");
    console.log(`   Environment: ${environment}`);
    console.log(`   Target: ${target}`);

    /** @type {import("webpack").Configuration} */
    return {
        target: target === "web" ? "web" : "electron-renderer",
        mode: production ? "production" : "development",
        devtool: production ? undefined : "eval-cheap-source-map",
        entry: {
            entry: "./src/main.ts",
            ...(production ? {} : {"icon-gallery": "./dev/icon-gallery.ts"})
        },
        output: {
            path: path.resolve(__dirname, "dist"),
            filename: production ? "[name].[contenthash].bundle.js" : "[name].bundle.js"
        },
        resolve: {
            extensions: [".ts", ".js"],
            modules: [
                path.resolve(__dirname, "src"),
                path.resolve(__dirname, "src/core"),
                path.resolve(__dirname, "dev-app"),
                path.resolve(__dirname, "node_modules"),
            ],
            fallback: {
                "fs": false,
                "process": false,
                "path": require.resolve("path-browserify"),
            },
            alias: {
                // Re-route all "import from "monaco-editor" to this so that MonacoWebpackPlugin
                // can do its job and only bundle the parts of monaco editor that we need and not
                // all of it. The "$" here is so we allow more specific imports like:
                // import {IQuickInputService} from "monaco-editor/esm/vs/platform/quickinput/common/quickInput"
                "monaco-editor$": "monaco-editor/esm/vs/editor/editor.api.js",
                "@windows": path.resolve(__dirname, "src/windows"),
                "@shells": path.resolve(__dirname, "src/shells"),
                "@plugins": path.resolve(__dirname, "src/core/@plugins"),
                "@dev": path.resolve(__dirname, "dev"),
                ...getAureliaAliases(production)
            }
        },
        optimization: {
            minimize: true,
            minimizer: [
                new TerserPlugin({
                    // Added these options so that passing class types as parameters (ex. EventBus) works.
                    // Without this webpack will mangle class names, breaking any calls to Function.name.
                    terserOptions: {
                        keep_classnames: true,
                        keep_fnames: true
                    }
                })
            ]
        },
        devServer: {
            historyApiFallback: true,
            //open: !process.env.CI,
            port: Number(process.env.SpaDevServerPort) || 9000,
            client: {
                progress: true,
                overlay: false
            },
        },
        module: {
            rules: [
                {test: /\.(png|svg|jpg|jpeg|gif)$/i, type: "asset"},
                {test: /\.(woff|woff2|ttf|eot|svg|otf)(\?v=[0-9]\.[0-9]\.[0-9])?$/i, type: "asset"},
                {test: /\.css$/i, use: ["style-loader", cssLoader, postcssLoader]},
                {test: /\.scss$/i, use: ["style-loader", cssLoader, postcssLoader, sassLoader]},
                {
                    test: /\.ts$/i,
                    use: [
                        {
                            loader: "ts-loader"
                        },
                        "@aurelia/webpack-loader"
                    ],
                    exclude: /node_modules/
                },
                {
                    test: /[/\\]src[/\\].+\.html$/i,
                    use: "@aurelia/webpack-loader",
                    exclude: /node_modules/
                }
            ]
        },
        plugins: [
            // `chunks` is pinned so the app page never picks up a dev-only entry's bundle.
            new HtmlWebpackPlugin({
                template: "index.html",
                favicon: "../wwwroot/favicon.ico",
                chunks: ["entry"]
            }),
            !production && new HtmlWebpackPlugin({
                template: "dev/icon-gallery.html",
                filename: "icon-gallery.html",
                chunks: ["icon-gallery"]
            }),
            new Dotenv({
                path: `./.env${production ? '' : "." + environment}`,
            }),
            new MonacoWebpackPlugin({
                languages: [
                    "csharp",
                    "sql",
                    "json",
                    "css"
                ]
            }),
            analyze && new BundleAnalyzerPlugin(env.analyzeStatic
                ? { analyzerMode: "static", reportFilename: "bundle-report.html", openAnalyzer: false }
                : {}
            )
        ].filter(p => p),
        experiments: {
            topLevelAwait: true // Enables us to use await in src/main.ts
        }
    }
}

function getAureliaAliases(isProduction) {
    if (isProduction) {
        return {};
    }

    return [
        'aurelia',
        'fetch-client',
        'kernel',
        'metadata',
        'platform',
        'platform-browser',
        'route-recognizer',
        'router',
        'router-lite',
        'runtime',
        'runtime-html',
        'testing',
        'state',
        'ui-virtualization'
    ].reduce((map, pkg) => {
        const name = pkg === 'aurelia' ? pkg : `@aurelia/${pkg}`;
        try {
            const packageLocation = require.resolve(name);
            map[name] = path.resolve(packageLocation, `../../esm/index.dev.mjs`);
        } catch {/**/}
        return map;
    }, {});
}
