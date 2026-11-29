# Building the documentation

For maintainers of the package.

The HTML in `Documentation~/html/` is generated: never edit it by hand.

- Guides come from the Markdown pages in `Documentation~/`, the root `CHANGELOG.md`, `LICENSE.md` and the third-party
  notices. A new page must be added to `NAVIGATION` in `build_docs.py`.
- The API reference comes from the C# doc comments, with the examples in `examples/<Type>.md`. Every public and protected
  member needs a `<summary>`, its `<param>` tags and `<returns>`; a new public type must be added to `API_GROUPS`.

After editing any of these, run this from the package folder (it needs [uv](https://docs.astral.sh/uv/)):

```bash
uv run Documentation~/Source~/build_docs.py
```

An EditMode test fails when the HTML is out of date.
