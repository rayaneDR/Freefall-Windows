<div align="center">

# Freefall for Windows

**Speak a task. Watch your cursor work across apps. Press F8 to stop.**

An independent Windows x64 port of [Freefall](https://github.com/walidboulanouar/freefall) with local speech recognition and a floating voice panel.

**[Download Windows x64 · portable ZIP](https://github.com/rayaneDR/Freefall-Windows/raw/77b46ba89dcd0f81e412dc8db6c3e40104fc2435/Freefall-PC-x64.zip)**  |  [SHA-256](SHA256SUMS)

![Freefall voice panel showing Whole desktop, ChatGPT and Drive](Freefall.png)

</div>

## Try it

1. Extract the portable ZIP and open `Freefall.exe` as a standard Windows user. This preview is unsigned.
2. Choose **ChatGPT** if you use the Microsoft Store Codex app, or **Offline commands** to try simple tasks locally.
3. Pick **Whole desktop** and **Dry run** to preview. Switch to **Drive** when you want real mouse and keyboard input.
4. Click the microphone and review what will be shared. Try “Open Calculator”. Wait for **Listening** before giving the next instruction.

Press **F8** to end the session. You can also say “stop” while listening. Each session ends after six minutes.

## What you can try

| Mode | What happens |
| --- | --- |
| Whole desktop · Drive | Freefall can move the pointer, click and type across apps on the primary display. A floating indicator shows when it is listening or working. |
| One app · Background | Freefall sends input to the selected app. Some Windows apps ignore background input. |
| Guide or Dry run | Review guidance or a plan without posting input. |
| Offline commands | Try “scroll down”, “zoom in” or “open notepad”. General tasks need a vision model. |

Whisper transcribes speech locally. In **Settings → Voice**, choose a language or use automatic detection. Some Darija and French phrases map directly to commands, including “هبط لتحت” and “ouvre la calculatrice”. Recognition quality varies. Hands-free mode listens between tasks. The separate experimental Live mode uses a supported cloud API and one selected app.

## Privacy and limitations

Drive can operate real apps. Supervise each step and close sensitive windows before starting. Nearby speech can trigger commands. Confirmation checks can miss sensitive actions. Avoid passwords, payments, private messages and destructive tasks. Do not run as administrator.

When you choose a hosted provider, transcribed requests, screenshots and available on-screen text can go to that provider. Account limits and fees can apply. Optional saved keys use Windows DPAPI. Recent task details stay in memory until you quit or clear them. See [the user guide](Guide.txt).

This is an experimental port. The simulated desktop and local speech fixture passed smoke tests, and background input reached a dedicated test window. Full desktop Drive, live microphones and paid model sessions still need supervised testing. This project is independent of OpenAI and the upstream Freefall maintainers.

## Build from source

The portable archive supplies the runtime folders. To rebuild the Windows-specific parts, install the Rust MSVC toolchain with Visual Studio C++ build tools and the .NET Framework 4.x compiler. From the repository root on Windows, run the following PowerShell commands.

```powershell
git clone https://github.com/walidboulanouar/freefall.git upstream
git -C upstream checkout 67d375713405aab12cea4bc5eadab121d822af71
git -C upstream apply ../source/desktop.patch
cargo build --locked --release --manifest-path upstream/clients/Cargo.toml -p freefall-windows --bin freefall-windows
./source/build.ps1
```

Place the resulting `Freefall.exe` and `source` folder in the extracted portable folder. Copy `upstream/clients/target/release/freefall-windows.exe` to `bin/freefall-desktop.exe`. Keep the bundled `brain`, `bin`, and `voice` folders together. The public preview replaces local build paths in the Rust executable with same-length generic paths.

The Windows adapter and patch are provided under the [MIT license](LICENSE). The runtime uses the [upstream Freefall 0.3.0 distribution](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.0), [whisper.cpp b5907](https://github.com/ggml-org/whisper.cpp/releases/tag/b5907) and the [multilingual Whisper Tiny Q5_1 model](https://huggingface.co/ggerganov/whisper.cpp). Bundled dependencies retain their own licenses.

If you try a task, share the Windows version, chosen model, expected behavior and what actually happened in [Issues](https://github.com/rayaneDR/Freefall-Windows/issues). Keep screenshots, personal data and keys out of public reports.
