# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.10.2.3] - 2027-01-02

### Added
- `Session.LivelinessGetAsync` and `Session.GetLivelinessTokensAsync` (and native `Session.LivelinessGet` / `Session.GetLivelinessTokens`) for querying currently alive liveliness tokens (#3)
- `ZenohDotNet.Unity.Querier` wrapper and `Session.DeclareQuerierAsync` with main-thread callback dispatching

### Fixed
- Wait for all replies in `zenoh_querier_get` instead of returning before replies arrive, fixing `Querier.GetAsync()` when querying a `Queryable` on another thread or session (#4)
- Pass owned key expressions when declaring publishers and queriers in Rust FFI instead of transmuting borrowed C strings

## [1.10.2.1] - 2026-11-03

### Fixed
- Pin `rustls` to 0.23.45. 0.23.46 changes handshake behavior and crashes on Windows

## [1.10.2.0] - 2026-10-29

### Changed
- Updated the embedded Eclipse Zenoh Rust runtime to **1.10.2**

## [1.9.0.4] - 2026-09-23

### Fixed
- Include Unity `.meta` files for package documentation, manifests, top-level directories, and bundled license files
- Fail UPM package assembly when an asset is missing its `.meta` file

## [1.9.0.0] - 2026-06-01

### Changed
- Package versions now align with the embedded Zenoh runtime (`1.9.0.x` = Zenoh 1.9.0)
- Updated to Eclipse Zenoh Rust **1.9.0**
- Apache-2.0 license text and NOTICE bundled for native runtime redistribution

## [0.1.0] - 2026-01-30

### Added
- Initial release of ZenohDotNet.Unity package
- Session, Publisher, Subscriber support with UniTask integration
- Query/Queryable (request-response pattern)
- Main thread callback dispatching using `UniTask.Post()`
- Unity 2021.2+ support with .NET Standard 2.1
- Assembly definitions for Runtime and Editor
- Automatic dependency on com.cysharp.unitask (UPM)
- Dependency on ZenohDotNet.Native (NuGet for Unity)

### Features
- Async/await support via UniTask
- `UniTask.RunOnThreadPool()` for background operations
- Automatic main thread marshalling for callbacks
- Cancellation token support with `GetCancellationTokenOnDestroy()`
- Synchronous `Publisher.Put()` for Unity Update() loop
- Full cross-platform support (Windows, Linux, macOS on x64 and ARM64)

### Dependencies
- ZenohDotNet.Native >= 1.9.0.0 (via NuGet for Unity)
- com.cysharp.unitask >= 2.5.4 (via UPM)
