# Windows Handoff — Build, Fix, Pack & Verify the MTP Verification Plugin

**Audience:** an AI coding agent running on the user's **Windows** machine (with Visual Studio 2022 / .NET 8 SDK + WPF workload). Execute these steps in order. After each step, run its verification command and confirm the expected result before moving on. If a step fails, follow the **"If it fails"** guidance under that step — do not skip ahead.

## Context (why this file exists)

The plugin `Aml.Editor.Plugin.MtpVerification` was implemented on macOS. Everything cross-platform (the `.Core` project: services, DTOs, orchestration) is **fully tested and green** (31/31). But the WPF plugin shell (`Aml.Editor.Plugin.MtpVerification`, target `net8.0-windows7.0`) **could not be compiled on macOS** — WPF is Windows-only. So Tasks 9–12 of the plan were authored but never built.

Your job: build the WPF project, fix any API-surface mismatches against the *real* NuGet packages (which only restore on Windows), produce a loadable `.nupkg`, and run the manual sandbox test. The C# was written carefully against the Core project's real signatures, so Core-facing calls should compile as-is. The **uncertain** parts are the third-party API surfaces (AML Editor Contract 4.3.0 and `Microsoft.VisualBasic`), because those exact members can only be confirmed against restored packages.

- **Repo root:** the folder containing `Aml.Editor.Plugin.MtpVerification.sln`.
- **Branch:** `feature/mtp-verification-plugin` (confirm with `git branch --show-current`).
- **Do NOT** change the `.Core` project or its tests to make WPF compile. If something in Core genuinely needs to change, stop and report it — that's a design issue, not a build fix.
- **Do NOT** put the API key in any file, log, or commit. It is entered at runtime only.

---

## Step 0 — Prerequisites & sync

```powershell
git switch feature/mtp-verification-plugin
git pull --ff-only        # if a remote is configured; skip if this branch is local-only
git log --oneline -1      # expect: "docs: add manual sandbox test checklist ..." (4ab82af) or later
dotnet --info             # confirm a .NET 8 SDK is listed
```

**Verify:** on `feature/mtp-verification-plugin`, a .NET 8 SDK present.
**If it fails:** install the .NET 8 SDK and the "Desktop development with .NET" (WPF) workload via the VS 2022 installer, then retry.

---

## Step 1 — Restore & confirm the Core suite is still green

The Core tests are the safety net. Confirm they pass on Windows before touching the WPF layer.

```powershell
dotnet restore Aml.Editor.Plugin.MtpVerification.sln
dotnet test tests/Aml.Editor.Plugin.MtpVerification.Core.Tests
```

**Verify:** `Passed! - Failed: 0 ... Total: 31`.
**If it fails:** this is unexpected (they pass on macOS). Capture the failing test names and output and report — do not attempt a fix that weakens a test. The test project targets `net9.0` by design; if the runtime is missing, install the .NET 9 runtime (SDK stays 8+9 side-by-side).

---

## Step 2 — Build the WPF plugin project (the main event)

```powershell
dotnet build src/Aml.Editor.Plugin.MtpVerification/Aml.Editor.Plugin.MtpVerification.csproj -c Debug
```

**Verify (success):** `Build succeeded`, and these files exist:
`src/Aml.Editor.Plugin.MtpVerification/bin/Debug/net8.0-windows7.0/Aml.Editor.Plugin.MtpVerification.dll`
and `...\Aml.Editor.Plugin.MtpVerification.deps.json`.

**If it fails — expected fix categories.** Read the compiler error and match it to one of these. All are *member-name / availability* drift against packages that couldn't restore on macOS — the fixes are name adjustments that preserve behavior, not logic changes.

### 2a. AML Editor Contract 4.3.0 base-class / interface members
Files: `MtpVerificationView.xaml.cs`, `MtpVerificationView.xaml`.
The view is `MtpVerificationView : PluginViewBase, ISupportsThemes`. The code was written against the 4.2.0-era examples in the user's Obsidian vault; 4.3.0 member names may differ. Likely error sites:

- `DisplayName = "MTP Verification";` — if `PluginViewBase` has no settable `DisplayName`, find the real property (candidates: `DisplayName`, `Name`, `Header`, or a `PaneInformation`/`InitInfo` object). Inspect the type to confirm:
  ```powershell
  # find the Contract DLL that restored, then dump its public surface
  Get-ChildItem "$env:USERPROFILE\.nuget\packages\aml.editor.plugin.contract\4.3.0" -Recurse -Filter *.dll
  ```
  Open that DLL in the VS Object Browser (or decompiler) and read the real members of `PluginViewBase`, `ISupportsThemes`, and `ApplicationTheme`.
- `public void OnThemeChanged(ApplicationTheme theme)` — confirm the interface method name and the enum type name on `ISupportsThemes`. If the method is named differently (e.g. `ChangeTheme`) or the parameter type differs, rename to match the interface exactly.
- XAML namespace `xmlns:contract="http://www.automationml.org/amlPlugin"` and root element `<contract:PluginViewBase>` — if XAML load fails, confirm the assembly's `XmlnsDefinition` maps that URI to the Contract namespace. If not, replace with a `clr-namespace:` mapping to the actual namespace of `PluginViewBase`.
- If the base class requires an icon via a member like `PaneImage`, set it in the constructor from `Plugin.png` (already in the project as a `Resource`).

**Rule for 2a fixes:** change only the *name/type* to match the real 4.3.0 API. The intent (docked view named "MTP Verification", theme re-applied on change, VM as `DataContext`) must stay identical.

### 2b. `Microsoft.VisualBasic.Interaction.InputBox` not found
File: `MtpVerificationView.xaml.cs`, method `OnSettingsClick`.
`Microsoft.VisualBasic.Interaction.InputBox(...)` is used as a minimal key-entry dialog. If the compiler can't resolve `Microsoft.VisualBasic`:

- **Preferred fix:** replace the `InputBox` call with a tiny inline WPF prompt so there's no extra dependency. Keep the same behavior — get a string, and if non-empty call `_vm.SaveKey(input.Trim())`. Minimal replacement:
  ```csharp
  private void OnSettingsClick(object sender, RoutedEventArgs e)
  {
      var win = new Window
      {
          Title = "MTP Verification — Settings",
          Width = 380, Height = 140, WindowStartupLocation = WindowStartupLocation.CenterOwner,
          Owner = Window.GetWindow(this)
      };
      var box = new System.Windows.Controls.PasswordBox { Margin = new Thickness(12) };
      var ok = new System.Windows.Controls.Button { Content = "Save", Width = 80, Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Right };
      var panel = new System.Windows.Controls.StackPanel();
      panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "Enter your Semodia API key:", Margin = new Thickness(12, 12, 12, 0) });
      panel.Children.Add(box);
      panel.Children.Add(ok);
      win.Content = panel;
      ok.Click += (_, _) => { win.DialogResult = true; win.Close(); };
      if (win.ShowDialog() == true && !string.IsNullOrWhiteSpace(box.Password))
          _vm.SaveKey(box.Password.Trim());
  }
  ```
  (This is strictly better than `InputBox` — the key is masked. Prefer it.)
- **Alternative:** add `<UseWindowsForms>false</UseWindowsForms>` is not needed; if you keep `InputBox`, add a `<FrameworkReference Include="Microsoft.WindowsDesktop.App" />` is already implied by WPF — the real gap is the `Microsoft.VisualBasic` assembly; add `using Microsoft.VisualBasic;` won't help if the assembly isn't referenced. Just use the WPF replacement above.

### 2c. `ControlzEx.Theming.ThemeManager` not found
File: `MtpVerificationView.xaml.cs`, method `OnThemeChanged`.
`ControlzEx` ships transitively with MahApps.Metro. If it doesn't resolve, confirm the MahApps 3.0.0-rc0529 package restored and that `ControlzEx` is in its dependency tree. If the namespace differs in this version, use the VS "Add using" quick-fix to locate `ThemeManager`, or fall back to MahApps' own `ThemeManager` (`MahApps.Metro.Theming`). The behavior to preserve: on theme change, detect the app theme and re-apply it to this control's resources. If you cannot resolve a theming API quickly, it is acceptable to make `OnThemeChanged` a no-op body **temporarily** and leave a `// TODO(windows): wire theming` — the plugin still loads and works; theming is polish. Report this if you do it.

**After any 2a/2b/2c fix:** re-run the Step 2 build command until `Build succeeded`.

---

## Step 3 — Pack the `.nupkg` and confirm `deps.json` placement

AML Editor 6.4+ **requires** `{AssemblyName}.deps.json` inside `lib/<tfm>/` of the package, or the plugin silently fails to load.

```powershell
dotnet pack src/Aml.Editor.Plugin.MtpVerification/Aml.Editor.Plugin.MtpVerification.csproj -c Debug
```

Find the produced package and inspect it:

```powershell
$nupkg = Get-ChildItem src/Aml.Editor.Plugin.MtpVerification/bin/Debug -Filter *.nupkg | Select-Object -First 1
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::OpenRead($nupkg.FullName).Entries | Select-Object FullName
```

**Verify:** the entry list contains
`lib/net8.0-windows7.0/Aml.Editor.Plugin.MtpVerification.dll` **and**
`lib/net8.0-windows7.0/Aml.Editor.Plugin.MtpVerification.deps.json`.
Also confirm **no** `Aml.*` or `MahApps.Metro` runtime DLLs are inside `lib/` (they must be excluded — the host provides them).

**If `deps.json` is missing from `lib/`:** the csproj already has a `<None Include="$(OutputPath)$(AssemblyName).deps.json" Pack="true" PackagePath="lib/$(TargetFramework)/..." />` item. It only works if the file exists at pack time — so ensure Step 2's build ran first (it generates `deps.json`). If it's still missing, verify `$(OutputPath)` resolves (it should be `bin/Debug/net8.0-windows7.0/`); if not, hardcode the relative path in the `<None Include>` and re-pack.
**If runtime `Aml.*` DLLs ARE present in `lib/`:** confirm every `Aml.*` and `MahApps.Metro` `PackageReference` in the csproj has both `PrivateAssets="all"` and `<ExcludeAssets>runtime</ExcludeAssets>`.

---

## Step 4 — Manual sandbox test

Follow `docs/MANUAL_TEST.md` (already in the repo) end-to-end in the AmlEditorPlugInSandbox. You will need a **real Semodia API key** and a **real `.mtp` file** — ask the user to provide both if you don't have them; do not fabricate a key.

Summary of what to do (full checklist in `docs/MANUAL_TEST.md`):
1. Launch AmlEditorPlugInSandbox (V8 SDK).
2. Plugin Manager → Settings → add `src/Aml.Editor.Plugin.MtpVerification/bin/Debug` as a plugin source → Update → Install.
3. Work through every checkbox: panel docks right, no load exceptions, light/dark readable, Settings key verify (valid → "API key verified.", invalid → "API key rejected by server."), Open MTP → context line, Validate → summary + colored severity rows, Cancel mid-flight is clean, corrupt file → friendly error, editor stays stable.

**Verify:** every box in `docs/MANUAL_TEST.md` is checked. Record any failure as a concrete bug (what you did, what happened, what you expected) and report it — do not silently "fix and move on" for behavior bugs; surface them first.

---

## Step 5 — Commit any fixes & report back

If you changed files in Step 2 (member-name fixes, the settings dialog, theming), commit them:

```powershell
git add src/Aml.Editor.Plugin.MtpVerification
git commit -m "fix: reconcile WPF shell with Contract 4.3.0 / Windows APIs (built + sandbox-verified)"
```

End-of-run report to the user must state, explicitly:
- Whether the WPF project **builds** on Windows (yes/no; if fixes were needed, which member names changed).
- Whether the `.nupkg` contains `deps.json` under `lib/net8.0-windows7.0/`.
- Which `docs/MANUAL_TEST.md` checkboxes **passed** and which (if any) **failed**, with details.
- Any temporary shortcuts taken (e.g. theming no-op) that need follow-up.

Once the build is green, the package is correct, and the manual checklist passes, the branch is ready for the user to finish/merge. Do **not** merge or open a PR unless the user asks.

---

## Quick reference — what's known-good vs. needs-confirming

| Area | Status |
|---|---|
| `.Core` services/DTOs/orchestration | ✅ tested green (31/31), do not modify |
| VM ↔ Core calls (`reader.Read`, `orchestrator.ValidateAsync`, `secrets`, `client`, `mapper`) | ✅ signatures verified against Core; should compile as-is |
| `ViolationRow` bindings in XAML (`Severity`, `RuleId`, `ObjectName`, `Message`) | ✅ match the record |
| `SeverityToBrushConverter`, `RelayCommand`, `AsyncRelayCommand`, `DpapiSecretStore` | ✅ pure BCL/WPF; low risk |
| `PluginViewBase` / `ISupportsThemes` / `ApplicationTheme` members (Contract 4.3.0) | ⚠️ confirm names on Windows (Step 2a) |
| `Microsoft.VisualBasic.Interaction.InputBox` | ⚠️ likely replace with WPF PasswordBox (Step 2b) |
| `ControlzEx.Theming.ThemeManager` namespace | ⚠️ confirm on Windows (Step 2c) |
| `deps.json` inside `lib/<tfm>/` of the `.nupkg` | ⚠️ verify after pack (Step 3) |
