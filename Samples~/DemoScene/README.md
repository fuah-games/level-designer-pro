# Demo Scene

A finished island that shows the package in the Editor and at runtime.

1. Open the `DemoScene` scene. Select **Level Designer Engine** to explore its palette, terrain profile, texture profile
   and settings.
2. Press **Play** and click **New level** to build another island from a new seed. **Copy** puts the seed on the clipboard.
3. To build that island in the Editor, enter the seed under **Settings**, keep **Fixed** on, select **Demo Level** and
   choose **Build Level** in the component's context menu.

The recipe is in `DemoLevel.cs`. The materials use the Universal Render Pipeline, so they appear pink in other render
pipelines. All the models and textures were made for this package and are covered by its license.
