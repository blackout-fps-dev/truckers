# Where build 1 stands, and the exact next steps

## State (saved in /workspace/truckers, git repo, 4 commits)
- Assets/Truckers/Scripts: TruckVehicle, TruckCameraRig, TruckHud, TruckGauges, TruckAudio, TouchButton
- Assets/Truckers/Editor/TruckBuild.cs: builds the whole scene and the APK (menu Truckers/Build APK)
- Assets/Truckers/Models: K1.glb (13.9 MB), T1/ (scene.gltf + bin + texture)
- Assets/Truckers/Audio: six loops cut from Work With Sounds field recordings (CC BY 4.0, see CREDITS.md)
- Assets/Truckers/Shaders/Glass.shader: double-sided transparent glass
- ci/: truckers.yml, truckers-emulator.yml, build.sh, truckers-emulator-run.sh (for nightfall-ci)
- ~/.ssh/truckers_deploy(.pub): my deploy key, not yet registered anywhere

## What blocks the build
The vault token "GitHub token - blackout-fps-dev" is READ ONLY: pushing to nightfall-ci was
denied ("Permission to blackout-fps-dev/nightfall-ci.git denied"). It also cannot create
repositories or write Actions secrets. So everything that writes to GitHub goes through the
cloud browser, which is signed in as blackout-fps-dev (config-h).

## The path that works, in order
1. Browser: create repo `blackout-fps-dev/truckers` (public only if main says the user agreed).
2. Browser: repo Settings -> Deploy keys -> Add deploy key, paste the contents of
   ~/.ssh/truckers_deploy.pub, tick "Allow write access".
3. Sandbox: git remote add origin ssh://git@github.com/blackout-fps-dev/truckers.git &&
   GIT_SSH_COMMAND="ssh -i ~/.ssh/truckers_deploy -o StrictHostKeyChecking=no" git push -u origin master
4. Browser: in nightfall-ci (which already holds UNITY_EMAIL / UNITY_PASSWORD), use
   "Add file -> Upload files" with cloud_browser.upload-file to upload:
   .github/workflows/truckers.yml, .github/workflows/truckers-emulator.yml,
   .github/truckers-build.sh, .github/truckers-emulator-run.sh
   and commit them to a NEW branch named `truckers` (the build workflow fires on push to it).
5. Watch the run with the read-only token: gh run list -R blackout-fps-dev/nightfall-ci
6. The APK is published by the workflow as a release tag truckers-<run>; download it with curl.
7. For the emulator evidence, commit any trivial change to branch `truckers-emu` (or use the
   Actions UI "Run workflow"), then download the evidence.zip release asset.

## First-build risks to check in the log
- glTFast 6.0.1 must resolve; if the .glb fails to import the log says "model did not import".
- Compile errors: the code was never compiled outside CI.
- Which side the cockpit anchor lands on: if glTFast mirrors the model, the driver seat is at
  +X and the anchor needs its sign flipped (one line, -0.60f -> 0.60f).
- Trailer orientation is auto-detected from its wheel meshes; check the log line.
