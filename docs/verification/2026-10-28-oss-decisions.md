# Open-source reuse decisions

28 October 2026. This is an implementation/dependency decision record, not a claim of full product acceptance.

- Keep the existing Microsoft.Web.WebView21.0.4258.31 binding for an owned Chromium surface. The Evergreen runtime is separately installed/updated by Microsoft; this is not a custom Chromium fork or an unrestricted SDK redistribution claim.
- Keep Whisper.net1.9.1 and existing verified local model files; do not add a second speech engine or silently download models.
- Keep existing NAudio2.2.1 from OpenClicky.Input. The current upstream NAudio3 documentation requires net9 or newer; this project targets net8, so blindly upgrading to GitHub main is inappropriate. NAudio is MIT. Official repository https://github.com/naudio/naudio and loopback documentation https://naudio.github.io/NAudio/docs/WasapiLoopbackCapture.html . Existing2.x APIs remain usable; latest3.x-only examples are not copied into net8.
- Recording prototype uses a caller-selected installed ffmpeg, not a bundled executable. Local ffmpeg8.1 license output explicitly says GPLv3 or later. No ffmpeg or x264 binary is being copied into this repository/package. Distribution needs its own notice/source/compliance decision; process separation is not described as blanket clearance.
- ScreenRecorderLib https://github.com/sskodje/ScreenRecorderLib is an identified Windows-native recording alternative, not adopted or tested. Avoid layering another capture stack before safe lifecycle and current primitives are verified.
- Keep current OpenWork/OpenCode coordinator, connector system and Chrome extension. No automatic installations of OpenHands, LangGraph, ComfyUI, VoiceStudio or a second browser automation stack. Those are optional capability candidates, not missing dependencies whose installation alone would complete features.
- No third-party prompts, assets, credentials or backend calls from HeyClicky are copied. New REA evidence is static artifact identity only; existing clean-room feature notes remain reference behavior, not execution proof.
