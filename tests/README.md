# Plugin manifest regression

Build BCL and run the test against the resulting DLL from the repository root.

```powershell
pwsh -NoProfile -File ./tests/PluginManifestRegression.ps1 -AssemblyPath ./bin/Release/BigCityLegacy.dll
```

The test calls the production XML manifest writer and reader. It checks active and disabled activation-aware plugins alongside installed plugins that don't implement activation. It also checks that the reader still rejects inconsistent capability states and invalid activation flags. The game process is unnecessary for this test.
