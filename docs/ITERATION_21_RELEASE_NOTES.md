# RikerCommander 0.5.1 — iteration 21 menu parity pass

Iteration 21 starts from the complete Riker Commander V20 source archive and converts four concrete Total Commander screenshot gaps from partial to implemented behavior.

## Files menu

- **Encode File** now supports MIME/Base64, UUE and XXE output. The user selects the format, the original safe file name is embedded, 45-byte legacy transfer lines are emitted for UUE/XXE, and existing destination files are not overwritten.
- **Decode File** now supports MIME/Base64, UUE and XXE input, validates framing and line lengths, restores only a safe leaf file name, and avoids overwriting existing files. Classic BinHex 4.0 remains tracked as partial.
- **Create Checksum File(s)** now supports CRC32/SFV, MD5 and SHA-1 exactly as shown in the Total Commander reference, in addition to SHA-256 and SHA-512.
- **Verify Checksums** detects and verifies SFV, MD5, SHA-1, SHA-256 and SHA-512 manifests while retaining containment, duplicate, traversal, missing-file, mismatch, cancellation and symbolic-link protections.

## Commands menu

- **Volume Label** now prompts with the active volume's current label, applies a changed label through the platform API, and reports the refreshed label, file system, type, capacity and free space. Permission and platform restrictions are reported to the user.

## Tests and status

- Added known-value CRC32, MD5 and SHA-1 cases and round-trip coverage for all five manifest algorithms.
- Added MIME, UUE and XXE round-trip, embedded-name and empty-payload tests.
- Screenshot tracker: **83/83 rows classified**, with **56 Implemented**, **27 Partial**, and **0 Missing**.
- The source targets .NET SDK 10.0.100. Static validation was performed in the processing environment; a successful compilation is not claimed because no .NET SDK/compiler was available there.