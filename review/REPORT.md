# Photo Collage Screensaver: codebase review

**Reviewed:** December 11, 2026  
**Revision:** `fff7a384ac8facf69070ce03b903e1153258912c`  
**Scope:** All 41 tracked C# files (1,762 lines), all application XAML, project/solution configuration, dependency graph, EditorConfig, and repository/deployment documentation.  
**Deliverable:** Findings and recommendations only. Application source and configuration were left unchanged. Review evidence and a standalone diagnostic harness accompany this report.

## Assessment

The highest-value work is in image handling and application reliability. EXIF rotation calls an unsupported WPF API; orientation matching retains an unbounded queue; image loading has no decode-size budget; and filesystem work runs on the UI thread. These should take priority over cosmetic lint cleanup.

The ordinary Release build and publish both succeed. That clean build conceals substantial analysis debt: enabling nullable reference types and the full built-in analyzer set produces **88 distinct warnings**, including **18 nullability warnings**. Formatting verification finds two whitespace errors. There is no tracked test project or CI workflow in this revision.

The dependency audit reports **no known vulnerable packages** in the restored graph. This review establishes no critical or high-severity exploitable security vulnerability. Security improvements concern local resource exhaustion, explicit XML restrictions, native import policy, and dependency maintenance. The application reads user-selected files and local settings; it has no application-level HTTP listener, database, shell invocation, or authentication subsystem. A local input causing a crash is not, by itself, evidence of remote code execution or privilege escalation.

### Evidence and limits

| Check | Result | Evidence |
|---|---|---|
| Release build, original configuration | Pass; 0 warnings, 0 errors | [Build log](evidence/build.txt) |
| Publish, including `.exe` to `.scr` rename | Pass; `.scr` and PDB produced | [Publish log](evidence/publish.txt) |
| Nullable + all built-in analyzers + build style enforcement | Build succeeds; 176 warning emissions across WPF compilation stages; 88 distinct warnings in final compilation | [Analyzer log](evidence/analysis.txt), [Roslyn SARIF](evidence/analysis.sarif) |
| `dotnet format --verify-no-changes --severity warn` | Fails with two whitespace errors; source unchanged | [Format report](evidence/format-report.json) |
| NuGet vulnerability audit, including transitives | Pass; no reported vulnerable packages | [Audit JSON](evidence/nuget-audit.json) |
| Targeted source-linked reproductions | Reproduces queue growth, ordering/reload defects, XML migration failure, invalid settings acceptance, and logger failure | [Output](evidence/reproductions.txt), [Harness](repro/ReviewHarness.csproj) |
| WPF API contract inspection | Confirms `BitmapImage.Metadata` always throws | .NET 10 WindowsDesktop reference documentation and upstream WPF source; see R01 |
| Credential-pattern inspection | No candidates found in checkout text files | Simple heuristic only; not a credential-history scanner |

Validation ran on Linux using .NET SDK **10.0.405**, with `EnableWindowsTargeting=true` for WPF builds. The restored WindowsDesktop reference pack is **10.0.16**; [SDK details](evidence/dotnet-info.txt) are retained. Windows UI execution, WIC decode profiling, file-lock timing, mixed-DPI behavior, secure screensaver/resume behavior, and native callbacks were not exercised. Findings below distinguish executable reproductions, API-contract evidence, and items requiring Windows validation.

CodeQL was **not run**: its CLI is not installed and there is no existing CodeQL workflow in this checkout. The optional managed deep-security-scan coordinator and referenced runtime documents were unavailable through the connected tools. The security review instead used manual passes, source-linked reproductions, Roslyn security rules, and NuGet advisory data. This is not a claim that a managed scan or CodeQL analysis completed.

The harness links the actual settings, path repository, logger, and orientation-retrieval source. It substitutes small WPF-facing types to test retrieval decisions without a Windows desktop. Its startup-argument expression and shuffle comparison are isolated reproductions/benchmarks, not an execution of `App` or a full application benchmark. The delivered project also [builds from its final location](evidence/harness-build.txt) with zero warnings/errors.

## Prioritized findings

Priorities describe implementation order, **not security severity**. P1 means address first; P2 means meaningful correctness, robustness, or performance work; P3 means lower-risk cleanup or hardening.

| ID | Priority | Finding | Evidence strength |
|---|---|---|---|
| R01 | P1 | Fullscreen EXIF rotation reads unsupported metadata API | Source + framework API contract |
| R02 | P1 | Orientation matching accumulates skipped paths indefinitely | Source-linked reproduction |
| R03 | P1 | Image pipeline lacks decode-size and stream-lifetime control | Source; Windows profiling needed for magnitude |
| R04 | P1 | Enumeration and image preparation block the UI thread | Source; latency depends on library/storage |
| R05 | P2 | Deserialized settings are accepted without semantic validation | Source-linked reproduction |
| R06 | P2 | Image/metadata failures yield apparently successful blank controls | Source; Windows rendering validation needed |
| R07 | P2 | Legacy XML migration rejects its intended root names | Source-linked reproduction |
| R08 | P2 | Ordered playback reverses; reload mixes old and new paths | Source-linked reproduction |
| R09 | P2 | Random playback sorts the entire library to shuffle it | Source + isolated benchmark |
| R10 | P2 | Logging can fail inside recovery; dispatcher exceptions always continue | Source-linked logger reproduction + source |
| R11 | P2 | Monitor coordinates need DPI-aware verification | Source-derived risk; Windows verification pending |
| R12 | P2 | Native monitor callback uses an inaccurate signature | Source + Windows API signature |
| R13 | P3 | Folder selection dialog is not disposed | Analyzer + source |
| R14 | P3 | Position clamping concentrates photos on bottom/right edges | Direct algorithm inspection |
| R15 | P3 | Deployment documentation contradicts the x64 build | Project + documentation |
| R16 | P2 | Legacy XML accepts DTD entities without explicit restrictions | Analyzer + benign entity reproduction |
| R17 | P3 | Native imports omit an explicit system-library search policy | Analyzer; hardening, no demonstrated hijack |

### R01 — Fullscreen EXIF rotation reads an unsupported API

**Location:** [ImageProcessorFullscreen.cs:38](../src/PhotoCollageScreensaver/Collage/Imaging/ImageProcessorFullscreen.cs#L38), [ImageProcessor.cs:33](../src/PhotoCollageScreensaver/Collage/Imaging/ImageProcessor.cs#L33).

`GetRawImage()` returns a `BitmapImage`. When `RotateBasedOnEXIF` is enabled and grayscale is disabled, `GetExifRotationData()` reads that object's `Metadata` property. WPF explicitly documents this property as unsupported and throwing `NotSupportedException`. The pattern check `is not BitmapMetadata` does not protect against the getter throwing.

The exception occurs before `MainImage.Source` is assigned and is caught by `CollageImage_OnInitialized`, so the control can be returned without an image. This can turn the EXIF option into a blank fullscreen presentation. Grayscale wraps the source in `FormatConvertedBitmap`; the base `BitmapSource.Metadata` implementation returns null, so EXIF metadata is also unavailable along that route.

**Recommendation:** Read metadata from a `BitmapFrame`/decoder before grayscale or other transforms. Carry the orientation alongside the prepared image, then apply rotation consistently in color and grayscale modes. Decide whether to support mirrored orientations 2, 4, 5, and 7 as well as the existing 3, 6, and 8.

**Verification:** On Windows, test orientations 1, 3, 6, and 8 with grayscale on/off, EXIF enabled/disabled, missing metadata, and portrait/landscape monitors. Assert a non-null image and correct final dimensions. Add mirrored-orientation fixtures if that support is implemented.

**Framework evidence:** [BitmapImage.Metadata documentation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.media.imaging.bitmapimage.metadata), [WPF .NET 10 implementation](https://github.com/dotnet/wpf/blob/v10.0.0/src/Microsoft.DotNet.Wpf/src/PresentationCore/System/Windows/Media/Imaging/BitmapImage.cs#L128), [BitmapSource metadata implementation](https://github.com/dotnet/wpf/blob/v10.0.0/src/Microsoft.DotNet.Wpf/src/PresentationCore/System/Windows/Media/Imaging/BitmapSource.cs#L421).

### R02 — Orientation matching retains skipped paths without a bound

**Location:** [FullscreenImageRetriever.cs:25](../src/PhotoCollageScreensaver/Collage/Presenters/FullscreenImageRetriever.cs#L25).

Each rejected portrait path enters `_skippedPortraitPaths`; only portrait views drain that queue. With landscape-only monitors and portrait-only photos, every request constructs 21 candidate controls, returns the last, and retains 20 paths. The underlying repository cycles photos, so the same paths can enter the skipped queue repeatedly.

**Reproduction:** 100 landscape requests against portrait-only input retained **2,000 skipped paths** and created **2,100 controls**, disposing the 2,000 rejected controls. At the default four-second interval, the corresponding worst case for one monitor would add **432,000 queue entries per day**. This is a queue-entry calculation, not a measured production memory footprint.

**Recommendation:** Keep orientation metadata per unique path and select from bounded orientation pools, or cap/deduplicate a simpler skipped-path cache. Stop repeatedly searching an entire unsuitable set after establishing there is no match. Determine orientation before creating a full WPF control.

**Verification:** Exercise one-orientation libraries, one and multiple monitors, and repeated wraparound. Queue/cache size should remain proportional to unique photos; failed orientation searches should not perform 21 control constructions every tick indefinitely.

### R03 — Bound decode dimensions and make image stream lifetime explicit

**Location:** [ImageProcessor.cs:35](../src/PhotoCollageScreensaver/Collage/Imaging/ImageProcessor.cs#L35), [ImageProcessorCollage.cs:13](../src/PhotoCollageScreensaver/Collage/Imaging/ImageProcessorCollage.cs#L13), [CollageImage.xaml.cs:150](../src/PhotoCollageScreensaver/Collage/CollageImage.xaml.cs#L150).

The loader never sets `DecodePixelWidth` or `DecodePixelHeight`. It creates an original-resolution bitmap with `BitmapCacheOption.None`, then scales or converts it downstream. A 500-pixel display limit therefore does not establish a corresponding decode budget. High-resolution originals, grayscale conversion, multiple visible images, and fullscreen transitions can produce unnecessary native codec work and memory pressure.

For scale, an 8000 × 6000 buffer at four bytes per pixel is about **183 MiB**. That is an illustrative buffer size, not a measurement that every displayed photo retains that buffer: WIC laziness, codec scaling, and caches affect actual allocation.

`CacheOption.None` also leaves source access/lifetime to WPF's decode chain. Clearing `MainImage.Source` releases a reference; it does not deterministically close every decoder/stream at that point. The WPF implementation explicitly closes its decoder stream for `OnLoad` and otherwise retains the source chain.

**Recommendation:** Choose a decode target from the destination size and monitor scale, preserving aspect ratio and accounting for EXIF rotation. Apply the size budget before eager loading; then use a deliberately owned stream and `OnLoad` where appropriate. Freeze prepared images when crossing threads. Bound any decoded-image cache by bytes or a small count. Check extreme image dimensions using overflow-safe arithmetic.

Do not switch every original to eager full-resolution `OnLoad` without also bounding dimensions; that could increase peak memory.

**Verification:** Profile representative JPEG/PNG libraries, including large panoramas and high-resolution photos. Record private bytes, native allocations, handles, frame latency, and whether a displayed/removed file can be renamed or deleted. Compare collage/fullscreen and grayscale/color on Windows.

### R04 — Filesystem and image preparation run on the dispatcher

**Location:** [CollagePresenter.cs:34](../src/PhotoCollageScreensaver/Collage/Presenters/CollagePresenter.cs#L34), [FileSystemPhotoRepository.cs:24](../src/PhotoCollageScreensaver/Photos/FileSystem/FileSystemPhotoRepository.cs#L24), [CollagePresenter.cs:116](../src/PhotoCollageScreensaver/Collage/Presenters/CollagePresenter.cs#L116).

Startup enumerates the entire directory tree and materializes an array before showing windows. Dispatcher timer callbacks then perform path checks, image construction, metadata access, and matching work synchronously. Large libraries, slow disks, cloud placeholders, or network shares can delay startup and prevent keyboard/mouse exit handlers from running promptly. Orientation matching amplifies this work through R02.

**Recommendation:** Use cancellable background enumeration/preparation with a bounded handoff. Keep WPF control creation, canvas mutation, and animation on the dispatcher. Prepare immutable/frozen image data off-thread where the WPF APIs allow it. Serialize advances or otherwise prevent overlapping timer work if asynchronous loading is introduced. Avoid unbounded tasks or preloading the entire decoded library.

For traversal, explicitly decide how to treat reparse points/junctions and recursion depth; the current options enable recursion without an application-level depth or link policy. Also distinguish intentionally excluded/inaccessible folders from a genuinely empty library where useful.

**Verification:** Test a large folder, a delayed/disconnected share, and cancellation during startup/advance. Measure time to first image and input-to-exit latency, and verify no UI element is accessed from a worker thread.

### R05 — Settings need semantic validation at the file boundary

**Location:** [FileSystemSettingsRepository.cs:53](../src/PhotoCollageScreensaver/FileSystemSettingsRepository.cs#L53), [CollageSettings.cs:3](../src/PhotoCollageScreensaver/CollageSettings.cs#L3), [SetupViewModel.cs:51](../src/PhotoCollageScreensaver/Setup/SetupViewModel.cs#L51).

The loader recovers from malformed syntax and null configuration objects, but accepts invalid property values. The harness loaded this configuration unchanged:

```json
{
  "Directory": null,
  "Speed": 0,
  "MaximumSize": -1,
  "NumberOfPhotos": 2147483647,
  "Opacity": 2,
  "PhotoBorderType": 999,
  "MaximumRotation": -1
}
```

Consequences include a zero-interval dispatcher timer, effectively unbounded visible-photo retention, invalid transform/opacity values, and enum dictionary lookup failures. UI sliders do not constrain file edits or migrated data. Startup also slices the first argument to two characters without checking its trimmed length; empty, whitespace, and one-character argument values throw in the isolated reproduction.

**Recommendation:** Validate once after deserialization/migration and before exposing `Current`. Define permitted ranges, require a usable directory value, validate enum membership, and reject non-finite numbers. Decide whether invalid individual settings reset to defaults or invalidate the configuration, preserving the existing backup behavior. Parse command arguments with an explicit length check and ordinal case-insensitive comparisons.

**Verification:** Cover null/blank directories, zero/negative/very large numbers, unknown enum values, non-finite representations if accepted, missing properties, and short arguments. Verify malformed values cannot create a zero-delay timer or an unbounded photo count.

### R06 — Image and date errors are swallowed before success is established

**Location:** [CollageImage.xaml.cs:78](../src/PhotoCollageScreensaver/Collage/CollageImage.xaml.cs#L78), [CollageImage.xaml.cs:124](../src/PhotoCollageScreensaver/Collage/CollageImage.xaml.cs#L124), [CollagePresenterCollage.cs:25](../src/PhotoCollageScreensaver/Collage/Presenters/CollagePresenterCollage.cs#L25).

`CollageImage_OnInitialized` catches every exception and returns without a success/failure signal. The presenter can add the resulting control and count it as a displayed photo even when loading failed. Orientation matching then sees the default `IsPortrait=false` for a failed control. The EXIF bug in R01 is one trigger; corrupt files, files disappearing after `File.Exists`, and unsupported metadata are others.

Border-header/footer date retrieval runs before image loading. An invalid EXIF date converted with `Convert.ToDateTime` can prevent an otherwise valid image from loading. The current fallback handles absent dates but not malformed dates. Header/footer mode also opens and parses the photo separately from the image loader.

**Recommendation:** Make image preparation return an explicit result or propagate expected load failures to the presenter. Skip/quarantine failed photos with bounded retries and a clear all-photos-failed outcome. Make date text optional: parsing or metadata failure should fall back to the file date rather than cancel the image. Read image metadata once and reuse it for date/orientation decisions.

The catalog currently loads once. It does not discover new photos during a long session, and paths skipped because a file/share is temporarily unavailable may disappear from rotation until restart. Decide whether periodic, bounded rescan is wanted; avoid treating temporary disappearance as proof a photo should be forgotten forever.

**Verification:** Use one corrupt photo among valid photos, an entirely corrupt library, disappearing/reappearing files, and malformed/missing EXIF dates. A bad file should not generate blank controls indefinitely or stop valid photos from displaying.

### R07 — Legacy XML migration loses settings

**Location:** [FileSystemSettingsRepository.cs:104](../src/PhotoCollageScreensaver/FileSystemSettingsRepository.cs#L104).

The migration replaces `ScreensaverConfiguration` with `Configuration`, then constructs `XmlSerializer(typeof(CollageSettings))`, which expects the root `CollageSettings`. Both root names recognized by the migration logic therefore fail deserialization and trigger recovery to defaults.

**Reproduction:** A document specifying `MaximumSize=777` under either `Configuration` or `ScreensaverConfiguration` loads as the default **500**. The same document rooted at `CollageSettings` loads **777**. The rejected originals are backed up, so this is settings loss during migration rather than deletion of the original evidence.

**Recommendation:** Parse supported historical root names explicitly, using the matching serializer root or a small legacy migration model. Avoid global text replacement: it can also alter directory values containing the replaced word. Detect XML structurally enough to handle a valid document without an XML declaration.

**Verification:** Preserve real historical configuration fixtures for both roots, with non-default settings and a directory containing `ScreensaverConfiguration`. Assert values survive conversion and the saved replacement is valid current JSON.

### R08 — Ordered playback and reload state are incorrect

**Location:** [InMemoryPhotoPathRepositoryBase.cs:16](../src/PhotoCollageScreensaver/Photos/InMemory/InMemoryPhotoPathRepositoryBase.cs#L16), [InMemoryOrderedPhotoPathRepository.cs:10](../src/PhotoCollageScreensaver/Photos/InMemory/InMemoryOrderedPhotoPathRepository.cs#L10).

The initial queue preserves input order, but displayed paths are accumulated in `ConcurrentBag`, which does not preserve that order. Rebuilding the ordered queue from the bag changes the next cycle. With A/B/C, the actual nine-read sequence is:

```text
A, B, C, C, B, A, A, B, C
```

Separately, `LoadPathsIntoQueue()` clears pending paths without clearing the displayed set. After displaying A from A/B/C and loading only D, three reads return `D, D, A`: stale paths re-enter playback.

**Recommendation:** Preserve an ordered catalog and an index, or use an order-preserving cycle queue. Separate replacing the catalog from cycling it, and reset all related state when replacing it. Define what “in order” means: filesystem enumeration order is not guaranteed alphabetical order. Sort once with a documented comparer if name order is intended.

Current calls occur on the UI thread; this review does not infer a current multithreaded race merely from the use of concurrent collections. If loading moves off-thread, define ownership of the whole catalog/state transition, not just individual collection operations.

**Verification:** Assert several complete cycles, one-photo and empty catalogs, replacement after partial consumption, and deletion handling.

### R09 — Replace random-key sorting with a linear shuffle

**Location:** [InMemoryRandomPhotoPathRepository.cs:11](../src/PhotoCollageScreensaver/Photos/InMemory/InMemoryRandomPhotoPathRepository.cs#L11).

`OrderBy(item => Random.Shared.Next())` performs an O(n log n) sort to randomize each catalog cycle. It creates sort/key/index buffers and also has finite-key collisions. This application already targets a framework with `Random.Shared.Shuffle`.

**Isolated measurement:** For 100,000 strings over ten iterations after warmup, the retained run measured **211.85 ms / 24,024,328 allocated bytes** for random-key sorting, versus **20.86 ms / 8,000,280 bytes** for cloning the array and shuffling it. This shared-machine microbenchmark is directional evidence, not a guaranteed application speedup or a BenchmarkDotNet result. Both algorithms operate on the same preallocated string inputs; neither result includes WPF or disk I/O.

**Recommendation:** Materialize the unique catalog once, shuffle an array in O(n), then consume it without additional full-library copies where practical. Apply this alongside the state corrections in R08. Cryptographic randomness is unnecessary for photo ordering.

**Verification:** Check that each cycle contains each valid input path exactly once. Benchmark realistic catalog sizes and measure end-to-end startup separately from shuffle time.

### R10 — Recovery logging must not become a second failure

**Location:** [TextLogger.cs:16](../src/PhotoCollageScreensaver/Logging/TextLogger.cs#L16), [App.xaml.cs:42](../src/PhotoCollageScreensaver/App.xaml.cs#L42).

Every error path relies on synchronous directory creation and file append. The logger propagates failures such as a full disk, denied access, or a conflicting file where the log directory should be. The harness creates that harmless directory conflict and confirms `Log()` throws `IOException`. In `App_OnDispatcherUnhandledException`, logging runs before `e.Handled=true`, so that path is also vulnerable to a secondary exception.

The handler marks all successfully logged dispatcher exceptions handled, without distinguishing recoverable photo errors from failures that invalidate startup or application state. Other broad catches can leave black windows or incomplete controls. Daily files have no size/retention policy, and repeated failures can accumulate logs indefinitely. Default logging omits exception type and inner-exception details.

**Recommendation:** Make expected logging I/O failures non-throwing, with a minimal safe fallback such as tracing. Handle recoverable per-photo failures near the loader; use controlled shutdown or a usable error outcome for unexpected startup failures. Bound log size/retention and rate-limit repeated identical errors. Include enough exception context to diagnose failures while avoiding unnecessary personal-path exposure.

**Verification:** Exercise unavailable log storage, a conflicting `logs` file, repeated photo failures, and an unexpected startup exception. Original recovery/shutdown behavior must still complete when the logger cannot write.

### R11 — Verify monitor placement across DPI scales

**Location:** [Monitor.cs:20](../src/PhotoCollageScreensaver/Monitors/Monitor.cs#L20), [CollagePresenter.cs:68](../src/PhotoCollageScreensaver/Collage/Presenters/CollagePresenter.cs#L68).

Native monitor bounds are assigned directly to WPF `Left`, `Top`, `Width`, and `Height`. WPF uses device-independent units; native coordinate behavior depends on the process/thread DPI-awareness context. No explicit awareness/coordinate conversion policy is evident here. This is a credible mixed-DPI coverage/positioning risk, not a reproduced Windows failure.

**Recommendation:** Establish the intended DPI-awareness mode and use the appropriate per-monitor conversion or native positioning path. Avoid a single global scale factor for monitors with different scales.

**Verification:** Cover 100%, 150%, and 200% scaling, mixed-scale monitors, portrait monitors, and a secondary monitor with negative coordinates. Assert each screensaver window exactly covers its monitor without gaps or unintended overlap.

### R12 — Correct the native monitor callback declaration

**Location:** [DisplayDevices.cs:8](../src/PhotoCollageScreensaver/Monitors/DisplayDevices.cs#L8), [Monitor.cs:16](../src/PhotoCollageScreensaver/Monitors/Monitor.cs#L16).

The native `MONITORENUMPROC` signature receives an `LPRECT`; the managed delegate declares `RECT` by value. Use a matching `ref RECT`/pointer declaration and explicit appropriate marshaling, or reuse a maintained monitor wrapper. WinForms is already referenced, so its screen enumeration is one possible simplification if its behavior fits the requirements.

Do not describe this as a demonstrated exploitable memory-corruption vulnerability: this build targets x64, where struct argument conventions can mask a mismatch, and the callback does not use the rectangle. It remains an inaccurate contract worth correcting. Also inspect the `EnumDisplayMonitors` return value and handle zero discovered monitors explicitly; an empty view list currently reaches code that expects a view.

**Verification:** On Windows x64, compare all callback bounds with the OS display arrangement and test enumeration failure/no-display handling where feasible. [Native signature](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nc-winuser-monitorenumproc).

### R13 — Dispose the folder dialog

**Location:** [SetupViewModel.cs:132](../src/PhotoCollageScreensaver/Setup/SetupViewModel.cs#L132).

The disposable WinForms `FolderBrowserDialog` is created without deterministic disposal, confirmed by CA2000. Use a `using` declaration. This is a small, concrete resource-lifetime fix; it does not need a new abstraction.

**Verification:** Repeatedly open/cancel/select folders and confirm normal behavior and stable native handle usage.

### R14 — Choose positions from the available range instead of clamping

**Location:** [ImagePositionerCollage.cs:24](../src/PhotoCollageScreensaver/Collage/Imaging/ImagePositionerCollage.cs#L24).

The algorithm chooses a random position across the full viewport and clamps it to `viewport - control`. Every out-of-range draw lands on the same right/bottom position, producing visible edge clustering. Controls larger than the viewport produce a negative clamped position. Layout measurement also does not account for the rotated visual's full bounds.

**Recommendation:** Sample directly from the nonnegative usable range, deliberately handle oversized controls, and decide whether rotation should stay entirely within the screen. For example, a 500-unit-wide photo in a 1920-unit viewport currently assigns roughly 26% of horizontal draws to the same right-edge coordinate.

**Verification:** Check placement bounds for small/large/rotated controls and inspect the coordinate distribution. This is a visual correctness improvement, not a security issue.

### R15 — Correct deployment requirements and installation guidance

**Location:** [README.md:31](../README.md#L31), [docs/index.md:34](../docs/index.md#L34), [PhotoCollageScreensaver.csproj:10](../src/PhotoCollageScreensaver/PhotoCollageScreensaver.csproj#L10).

The project publishes only `win-x64`, framework-dependent, while the README describes a 32-bit installation and places the 64-bit file in `SysWOW64`. On 64-bit Windows, `System32` is the native 64-bit system directory; `SysWOW64` serves 32-bit components. The requirements should explicitly name the **x64 .NET 10 Windows Desktop Runtime**, rather than generic “.NET 10.0+”.

**Recommendation:** Update both the README and public documentation with one verified installation path/process for the shipped architecture, runtime prerequisites, settings/log locations, and how to uninstall. Keep 32-bit instructions only if an x86 artifact is actually built and tested. Clarify Windows Screen Saver Settings preview behavior: `/p` currently exits rather than rendering into the supplied preview handle.

**Verification:** Follow the documentation on a clean Windows x64 installation, including missing-runtime behavior, `/c`, `/s`, `/p`, and resume-to-sign-in behavior. Secure resume is an OS integration check; the absence of an application password dialog is not itself a finding.

### R16 — Explicitly restrict legacy XML parsing

**Location:** [FileSystemSettingsRepository.cs:107](../src/PhotoCollageScreensaver/FileSystemSettingsRepository.cs#L107).

CA5369 flags `XmlSerializer.Deserialize(TextReader)`. A benign test confirms an internal DTD entity is expanded into `Directory`. A separate entity pointing at a temporary marker file **does not resolve** on the tested .NET 10 runtime. Therefore this report does not claim confirmed XXE file disclosure. Entity-expansion limits and large-input behavior were not stress-tested.

**Recommendation:** Use an `XmlReader` with explicit `DtdProcessing.Prohibit`, `XmlResolver=null`, and an appropriate document-size limit for this small configuration format. Put a reasonable file-size limit before `ReadAllText` for either XML or JSON. Retain only the legacy XML features actually needed for migration.

**Security scope:** Input is a local per-user settings file. Exploitation would require an ability to influence that file; no remotely supplied XML entry point was found. Treat this as parser/resource hardening rather than a high-severity external attack path.

**Verification:** Legacy fixtures must migrate correctly while DTD/entity documents and oversized settings are rejected/recovered without resource spikes or external access.

### R17 — Constrain native imports to system libraries

**Location:** [DisplayDevices.cs:10](../src/PhotoCollageScreensaver/Monitors/DisplayDevices.cs#L10).

CA5392 flags both imports because no `DefaultDllImportSearchPaths` policy is specified. For these OS APIs, an explicit `DllImportSearchPath.System32` policy expresses the intended trust boundary. Evaluate `LibraryImport` after correcting signatures if source-generated interop adds value.

**Security scope:** Both imports target `user32.dll`, a Windows KnownDLL on normal supported Windows systems. This warning is not evidence that a colocated fake `user32.dll` can hijack the current application. The recommendation is defense in depth and future-proofing.

**Verification:** Confirm imports and callbacks still work on supported Windows x64 versions with the policy applied. Do not mechanically rewrite interop solely to silence diagnostics.

## Static analysis and lint plan

### What the expanded analysis actually found

The SARIF contains **91 results: 88 warnings and 3 notes**. The notes are two SYSLIB1054 suggestions and one IDE0007 suggestion. WPF runs compilation more than once, explaining the 176 warning emissions in the build summary. The warning counts below refer to the final compilation, not duplicated log lines.

| Diagnostic group | Count | Recommended treatment |
|---|---:|---|
| Nullable compiler diagnostics: CS8625, CS8612, CS8767, CS8618, CS8604, CS8603, CS8600, CS8622 | 18 | Enable nullable and correct contracts/initialization |
| CA1515: unnecessary public application types | 26 | Low priority; narrow visibility where appropriate |
| CA1805: explicit default field/property initialization | 7 | Low value cleanup; avoid mixing into substantive fixes |
| CA1031: broad exception catches | 7 | Review recovery behavior, especially R06/R10; not every boundary catch is wrong |
| CA1062: validate public parameters | 5 | Review actual entry points and annotations; do not add redundant null checks everywhere |
| CA1812 / CA1852: apparently uninstantiated types / sealable classes | 6 | Triage DI false positives and low-risk visibility improvements |
| CA1063 / CA2000: disposal pattern and ownership | 4 | Fix dialog lifetime; inspect animation ownership rather than disposing too early |
| CA5392 / CA5369: native load policy / XML serializer | 3 | Apply the scoped hardening described above |
| CA5394: non-cryptographic randomness | 2 | Suppress with local rationale for visual rotation/placement; no secret/security use |
| CA2227 / CA1002 / CA1008: API/enum design | 4 | Low priority; validate enum values instead of introducing a valid zero speed |
| CA1310 / CA1307 / CA1305 / CA1311 / CA1304: comparison/culture | 5 | Use ordinal protocol comparisons; deliberately choose culture for displayed dates |
| CA1822: method could be static | 1 | Low priority |
| **Total warnings** | **88** | |

Specific contract work includes optional `BitmapSource` parameters currently defaulting to null, nullable command parameters/events required by `ICommand`/`INotifyPropertyChanged`, deserializer results, the lazily initialized settings property, and potentially absent stack traces. Express genuine optional values accurately, or remove unused optional API surface. Keep `Current` non-null after boundary validation. Do not solve this with blanket `!` operators or disabled nullable warnings.

CA1812 flags both presenter implementations despite their DI registrations, so removing them would break startup. The unused `NullLogger` is a separate cleanup candidate. CA2000 also flags a dequeued `CollageImage`; its normal disposal occurs after fade-out through `RemoveImageFromPanel`. Verify fallback cleanup on animation/removal failure before deciding whether to suppress that instance. An immediate `using` would dispose it before its animation completes.

The two current formatting errors are [FullscreenImageRetriever.cs:31](../src/PhotoCollageScreensaver/Collage/Presenters/FullscreenImageRetriever.cs#L31) and [RelayCommand.cs:50](../src/PhotoCollageScreensaver/Commands/RelayCommand.cs#L50). Both are missing spaces. Fix these separately from behavior changes.

### Recommended enforcement

1. Enable nullable in the application and resolve the 18 diagnostics deliberately.
2. Set an explicit analyzer level, enable code-style enforcement during builds, and promote selected high-value rules to warnings/errors. Keep `latest-all` as an audit mode until noise is triaged; it should not force unrelated API churn.
3. Run formatting verification in CI using the existing EditorConfig. `.editorconfig` severity alone does not guarantee every IDE diagnostic is enforced by a regular build.
4. Once the selected baseline is clean, fail CI on new warnings. Use narrow suppressions with reasoning for framework/DI/visual-randomness cases.
5. Pin a supported .NET 10 SDK feature band with a deliberate patch-roll-forward policy, and set `LangVersion=latest` to make the stated repository policy explicit within that SDK. The current .NET 10 build already uses C# 14 by default; missing `LangVersion` is not a current compile defect.

An illustrative configuration to adopt after reviewing the resulting diagnostics is:

```xml
<PropertyGroup>
  <Nullable>enable</Nullable>
  <LangVersion>latest</LangVersion>
  <AnalysisLevel>latest-recommended</AnalysisLevel>
  <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  <NuGetAudit>true</NuGetAudit>
  <NuGetAuditMode>all</NuGetAuditMode>
</PropertyGroup>
```

## CodeQL, CI, and dependency improvements

Add a Windows CI job that restores, builds Release, runs the new regression tests, verifies formatting, and publishes the `.scr` to an artifact. Explicitly assert the expected `.scr` exists and no stale `.exe` is accidentally shipped. The current publish rename works in the reviewed configuration.

For CodeQL, use a C# job on a supported Windows runner with a .NET 10 SDK and a **manual build** of the WPF solution. An explicit build makes it clear that generated XAML code and Windows-targeting references are covered. Start with `security-extended`; optionally run the noisier quality suite separately. Trigger on pull requests, protected-branch pushes, and a schedule. Use least-privilege workflow permissions, reviewed/pinned action revisions, and upload CodeQL's own SARIF results. The accompanying Roslyn SARIF is not a CodeQL report.

Useful review targets are unsafe XML entry points, unmanaged imports, exception paths, disposal/stream ownership, and nullability contracts. CodeQL does not replace WPF integration tests, runtime memory profiling, or validation of settings-dependent timer behavior. Retain the concrete bugs above even if a scanner does not report them.

The restored graph contains `Microsoft.Extensions.DependencyInjection 10.0.1`, `Microsoft.Extensions.DependencyInjection.Abstractions 10.0.1`, and build tooling `Microsoft.NET.ILLink.Tasks 10.0.16`. NuGet reported no advisories for the graph. The feed lists DI **10.0.16** as an available stable 10.0.x patch at review time; evaluate an ordinary patch update with validation rather than treating the current package as vulnerable without an advisory.

Enable dependency-update automation for NuGet and GitHub Actions and run advisory checks regularly. Consider a committed NuGet lock file and locked restore for release builds. `NuGet.Config` adds nuget.org without clearing inherited sources; explicitly controlling inherited sources would make release inputs clearer. Package source mapping is useful if multiple feeds are actually needed.

Because publishing is framework-dependent, deployed machines' .NET/Windows Desktop runtime patch levels matter independently of package audit results. Document the supported runtime and update expectations. An SBOM and signed release artifact/checksums would improve release provenance; this review did not assess published binaries, signing infrastructure, branch protection, GitHub-hosted settings, or historical secrets.

## Performance work beyond the first fixes

Prioritize measured hotspots after R02–R04 and R09. The following are candidates, not measured regressions:

- **Duplicate metadata parsing:** Share a single metadata read for date, orientation, and selection. The border path currently creates a separate frame before the image loader opens the file again.
- **Rendering effects:** Every image has a `DropShadowEffect`, including fullscreen images. Windows always allow transparency even when background opacity is 1. Profile GPU composition and memory on target hardware before selectively removing unnecessary effects/transparency.
- **Collection overhead:** Current control/repository operations are serialized by the UI dispatcher, yet several structures use concurrent collections. Simpler collections may reduce overhead after ownership is established. Do not replace them blindly while simultaneously introducing background loading.
- **Control lookup:** Removal scans every view and checks its canvas children. Keeping the owning view with each queued control can avoid repeated searches, but this is unlikely to outrank image decode work for the default small photo count.
- **Timer/animation ownership:** Store and stop the timer and make final cleanup explicit if presenter lifetime becomes reusable. Shutdown currently ends the process, so this review does not claim a demonstrated long-lived timer leak across previews. Ensure failed fade-out still removes/disposes a control.
- **Catalog allocations:** Enumeration materializes an array, then feeds other containers and shuffle buffers. An immutable catalog with separate traversal/shuffle state can avoid repeated whole-library allocations without preloading image data.

Measure time to first image, p95 advance latency, input-to-exit latency, private bytes/handles over a long run, and CPU/GPU utilization. Include large libraries, high-resolution photos, same-orientation libraries, mixed monitors, malformed files, and slow network storage. Record the image corpus, display scales, runtime, and machine with every performance comparison.

## Suggested implementation sequence and acceptance checks

| Batch | Work | Acceptance criteria |
|---|---|---|
| 1: correctness and bounded state | R01, R02, R05, R06, R07, R08, R10 | Source-level regression tests pass; no blank-image success result; bounded orientation state; settings survive migration; logging failure cannot defeat recovery |
| 2: image performance | R03, R04, R09; reuse metadata | Reduced decode/advance cost on the same corpus; bounded prefetch/cache; responsive cancellation; stable handles and memory |
| 3: Windows integration | R11, R12, R15 | Exact monitor coverage at mixed DPI; correct native callbacks; verified installation and secure resume behavior |
| 4: quality and hardening | R13, R14, R16, R17; nullable/analyzers/CI | Clean selected diagnostic baseline; format passes; parser limits enforced; reproducible release and advisory checks |

No test project is tracked under `/src` despite the AGENTS.md description mentioning unit tests. Add a small .NET 10 test project for settings, traversal state, and selection logic, plus Windows-targeted tests for WPF image processing. The supplied harness is review evidence, not a substitute for that regression suite. Keep individual fixes small and pair them with tests for the reproduced behavior rather than broad refactoring.

## Reproducing the checks

From the repository root, with a .NET 10 SDK installed:

```sh
dotnet build src/PhotoCollageScreensaver.slnx -c Release -p:EnableWindowsTargeting=true

dotnet build src/PhotoCollageScreensaver.slnx -c Release --no-restore -t:Rebuild \
  -p:EnableWindowsTargeting=true -p:Nullable=enable \
  -p:AnalysisLevel=latest-all -p:EnforceCodeStyleInBuild=true

dotnet format src/PhotoCollageScreensaver.slnx \
  --verify-no-changes --no-restore --severity warn

dotnet list src/PhotoCollageScreensaver/PhotoCollageScreensaver.csproj package \
  --vulnerable --include-transitive --no-restore --format json

dotnet run --project review/repro/ReviewHarness.csproj -c Release

dotnet publish src/PhotoCollageScreensaver/PhotoCollageScreensaver.csproj \
  -c Release -p:EnableWindowsTargeting=true -o /tmp/photocollage-review-publish
```

These examples use shell line continuations. On Windows, omit `EnableWindowsTargeting` if unnecessary and choose a local publish-output path. On Linux, export `EnableWindowsTargeting=true` for the `format` and `list package` commands as well. The initial package-list attempt without that environment property failed with `Sequence contains no matching element`; the corrected audit completed successfully. NuGet advisory results and performance timings will change over time.

The original build required .NET named process primitives unavailable in the filesystem sandbox, so the successful .NET checks ran through approved command escalation. No source edits were required to build, publish, or run the source-linked reproductions.
