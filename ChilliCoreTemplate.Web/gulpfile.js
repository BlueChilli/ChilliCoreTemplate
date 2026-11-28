"use strict";

const fs = require("fs"),
    { Transform } = require("stream"),
    lightningcss = require("lightningcss"),
    gulp = require("gulp"),
    concat = require("gulp-concat"),
    terser = require("gulp-terser"),
    sass = require("gulp-sass")(require("sass")),
    stripJsonComments = require("strip-json-comments");

const bundleconfig = JSON.parse(
    stripJsonComments(fs.readFileSync("./bundleconfig.json", "utf8"))
);

const regex = {
    css: /\.css$/,
    js: /\.js$/,
    fonts: /\.assets$/
};

gulp.task("min:js", eachBundle(regex.js, function (bundle) {
    return gulp
        .src(bundle.inputFiles, { base: "." })
        .pipe(concat(bundle.outputFileName))
        .pipe(
            terser({
                mangle: false,
                ecma: 6
            })
        )
        .on("error", function (e) {
            console.log(e);
        })
        .pipe(gulp.dest("."));
}));

// Sass compiles the plain .css inputs too, then lightningcss minifies the concatenated bundle (Sass's compressed
// output alone leaves bootstrap.min.css about a fifth larger).
// Bootstrap 5 is built on @import, so that deprecation is silenced along with warnings from node_modules.
gulp.task("min:css", eachBundle(regex.css, function (bundle) {
    return gulp
        .src(bundle.inputFiles, { base: "." })
        .pipe(
            sass({
                loadPaths: ["node_modules"],
                style: "compressed",
                quietDeps: true,
                silenceDeprecations: ["import"]
            }).on("error", sass.logError)
        )
        .pipe(concat(bundle.outputFileName))
        .pipe(minifyCss())
        .pipe(gulp.dest("."));
}));

gulp.task("clean", function (done) {
    bundleconfig.forEach(function (bundle) {
        fs.rmSync(bundle.outputFileName, { force: true });
    });
    done();
});

// Gulp 5 reads files as UTF-8 unless told otherwise, which corrupts fonts and images.
gulp.task("assets", eachBundle(regex.fonts, function (bundle) {
    return gulp
        .src(bundle.inputFiles, { encoding: false })
        .pipe(gulp.dest(bundle.outputFolder));
}));

gulp.task("min", gulp.series("assets", "min:js", "min:css"));
gulp.task("default", gulp.series("clean", "min"));

gulp.task("watch", function () {
    getBundles(regex.js).forEach(function (bundle) {
        gulp.watch(bundle.inputFiles, gulp.series("min:js"));
    });

    getBundles(regex.css).forEach(function (bundle) {
        gulp.watch(bundle.inputFiles, gulp.series("min:css"));
    });
});

// Browsers from 2021 on. Without targets lightningcss writes newer syntax such as (width>=992px) media ranges,
// which Safari only reads from 16.4; set too low it rewrites :not(a,b) into prefixed :-webkit-any() copies.
// Versions are encoded as major << 16.
const cssTargets = { chrome: 90 << 16, edge: 90 << 16, firefox: 88 << 16, safari: 14 << 16, ios_saf: 14 << 16 };

function minifyCss() {
    return new Transform({
        objectMode: true,
        transform(file, encoding, callback) {
            // Sass marks non-ASCII output with a byte order mark, which concat leaves mid-bundle. Lightningcss
            // can't parse one there and drops the rule after it (summernote's @font-face), so strip them all
            // and declare the encoding once at the top instead.
            const css = file.contents.toString().replace(/﻿/g, "");

            // errorRecovery drops rules it can't parse (old IE hacks in vendor CSS), as a browser would.
            const output = lightningcss.transform({
                filename: file.relative,
                code: Buffer.from(css),
                minify: true,
                targets: cssTargets,
                errorRecovery: true
            });
            output.warnings.forEach(function (w) {
                console.log(`${file.relative} ${w.loc.line}:${w.loc.column} ${w.message}`);
            });
            const minified = output.code.toString();
            file.contents = Buffer.from(/[^\x00-\x7F]/.test(minified) ? '@charset "UTF-8";' + minified : minified);
            callback(null, file);
        }
    });
}

function getBundles(regexPattern) {
    return bundleconfig.filter(function (bundle) {
        return regexPattern.test(bundle.outputFileName);
    });
}

// One task per bundle, run in parallel. Replaces merge-stream, which doesn't work with gulp 5's streams.
function eachBundle(regexPattern, build) {
    const tasks = getBundles(regexPattern).map(function (bundle) {
        const task = function () {
            return build(bundle);
        };
        task.displayName = bundle.outputFileName;
        return task;
    });
    return tasks.length ? gulp.parallel(tasks) : function (done) { done(); };
}
