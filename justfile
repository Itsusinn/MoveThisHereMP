set windows-shell := ["pwsh.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command"]

default:
    @just --list

# Build both mods and run all tests without contacting Steam.
test:
    .\build.cmd -Configuration Release -Test

# Compare MoveThisHere with the current Workshop download.
verify:
    .\scripts\workshop.ps1 -Mod MoveThisHere -Action Verify -Desktop

# Test, publish changed MoveThisHere files to the existing item and verify the download.
release:
    .\scripts\workshop.ps1 -Mod MoveThisHere -Action Publish -Desktop
