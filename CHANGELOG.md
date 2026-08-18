# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-08-18

### Added

- "Open MTP file" command that reads an MTP/AMLX container or a bare `.aml` file, extracts the embedded AML, and loads it into the editor's own document view
- Email + password sign-in to the Semodia MTP Platform, with the resulting JWT cached for the session and credentials stored via Windows Credential Manager
- "Validate" command that submits the open container for validation and polls for the generated PDF report with a fixed backoff schedule
- Local preflight checks (file exists, non-empty, valid ZIP, contains an `.aml` entry) that run before any network call
- Onboarding window shown on first activation, and a settings window for behaviour options
- Theming that follows the host editor's MahApps/ControlzEx theme
