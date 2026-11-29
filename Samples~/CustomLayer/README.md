# Custom Layer

`TerraceLayer.cs` is a terrain layer written outside the package. It turns the ground into flat steps.

1. Open a Terrain Profile (or the **Terrain Generation** section of a Level Designer Engine).
2. Click **+** under the layer list and choose **Terraces - flat steps** under **Custom**.
3. Place it after the layers that make the ground, then click **Generate Terrain**.

Read the script to see what a layer needs: `[Serializable]`, a constructor without parameters, and `Apply`. The rules and
optional members are in the package documentation, under **Custom layers**.
