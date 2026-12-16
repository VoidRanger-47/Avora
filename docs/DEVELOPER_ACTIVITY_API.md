# Dynamic Island Developer Activity & Extension API (`v1.0.0`)

## 1. Security Invariants

- **Declarative Data Only:** Third-party integrations publish JSON payloads (`DeveloperActivityPayload`) validated strictly by `DeveloperActivityValidator`.
- **Zero Arbitrary Code Execution:** Activity payloads and island presets cannot carry scripts, binaries, or reflection type names.
- **Permission Scoped:** Publishers declare capabilities (`PublishLiveActivity`, `UpdateProgress`, `InvokeDeclaredAction`) and are rate-limited and string-bounded.

---

## 2. `DeveloperActivityPayload` JSON Schema

```json
{
  "schemaVersion": "1.0.0",
  "publisherId": "com.example.downloader",
  "publisherName": "Example File Client",
  "activityId": "dl-build-2026",
  "kind": "Download",
  "priority": "BackgroundProgress",
  "title": "Downloading SDK Package",
  "subtitle": "142 MB of 285 MB • 12.4 MB/s",
  "iconGlyph": "\uE896",
  "accentHex": "#5E8BFF",
  "progress": 0.498,
  "isIndeterminate": false,
  "durationSeconds": 0,
  "autoExpand": false,
  "actions": [
    {
      "actionId": "open-folder",
      "label": "Open Folder",
      "actionType": "DismissOrNotify"
    }
  ]
}
```

## 3. Validation Rules (`DeveloperActivityValidator`)

1. `schemaVersion` must start with `1.`.
2. `publisherId` and `activityId` must match `^[a-zA-Z0-9._-]{2,64}$`.
3. `title` is required (`<= 80` chars); `subtitle` is optional (`<= 140` chars).
4. `progress`, when provided, is clamped/validated in `[0.0, 1.0]`.
5. `accentHex`, when provided, must match `#RGB`, `#RRGGBB`, or `#AARRGGBB`.
6. Maximum 3 interactive actions per activity; action labels `<= 24` chars.
7. Disallowed control characters or script URI schemes (`javascript:`, `vbscript:`, `powershell:`, `cmd:`) are rejected.
