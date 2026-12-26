# Making a release

1. In `Directory.Build.props`, set `<Version>`. Below 1.0 a release is marked as a pre-release.
2. In `docs/CHANGELOG.md`, add a section `## VERSION · DATE · Subject` on top of the updates it contains. Its text becomes the text of the release; `scripts/release-notes.sh VERSION` shows it.
3. Push both to `main`. To try everything without publishing: Actions, Release, Run workflow.
4. Tag it and push the tag, without a `v`:

   ```sh
   git tag 0.1.0 && git push origin 0.1.0
   ```

`.github/workflows/release.yml` then tests the game, builds the four packages with `scripts/publish.sh`, tries them on Linux, Windows and macOS runners, and publishes them with their checksums. Afterwards it rebuilds the [web page](https://bill092738.github.io/hk-night-bus/), which links to the newest release.

What the runners can show: on Linux the packaged game draws a picture. On macOS the signature is valid, the program starts, and on Apple silicon it draws a picture; compare it with the one from Linux among the artifacts. On Windows the program starts. They have no graphics card, so nobody has *played* the Windows and Mac packages there.
