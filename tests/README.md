# Tests

Run everything (from the repository root):

```
dotnet test --solution Ww.Blaze.slnx
```

Fast loop, without the tests tagged `[Category("Slow")]`:

```
dotnet test --project tests/Ww.Blaze.Rules.Tests --treenode-filter "/*/*/*/*[Category!=Slow]"
```

Warnings are errors (`Directory.Build.props`), so an async assertion that is not awaited (CS4014) fails the build.

## UI renders

The Avalonia tests save PNG files under `renders/` in their output folder. These are **review artifacts only**: nothing
compares them with a baseline, so a visual regression does not fail a test. Look at them after changing the UI.
