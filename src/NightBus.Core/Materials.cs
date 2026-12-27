namespace NightBus.Core;

/// <summary>What the names of materials in the models stand for: the shader that draws them, and the texture without its ending.</summary>
public static class Materials
{
    public static (string Tech, string Tex) Of(string mat) => mat switch
    {
        "window" => ("Window", "rooms"),
        "shop" => ("Shop", "shopfronts"),
        "wall" => ("Surface", "plaster"),
        "tile" => ("Surface", "tiles"),
        "mosaic" or "mosaic_green" => ("Surface", "mosaic"),
        "shutter" => ("Surface", "shutter"),
        "awning" or "awning_red" or "cloth_a" or "cloth_b" or "cloth_c" => ("Surface", "fabric"),
        "metal" or "metal_green" or "metal_dark" or "steel" or "rust" => ("Surface", "metal"),
        _ when mat.StartsWith("who") => ("Person", mat),
        "pane" => ("Pane", "plaster"),
        _ when mat.StartsWith("rm_") => ("Room", "room_" + mat[3..]),      // of the furnished room; the model itself says more, see room_bake.py
        "inp_plaster" or "inp_concrete" => ("Interior", mat[4..]),
        _ when mat.StartsWith("in") => ("Interior", "shops"),
        "flag" => ("Sign", "flags"),
        "plate" => ("Sign", "plates"),
        "ad" => ("Sign", "ads"),
        "bay" => ("Sign", "bays"), "board" or "kiosk" => ("Sign", mat), "wayf" or "wayb" => ("Sign", "ways"),
        _ when mat.StartsWith("dt_") => ("Sign", "details"),          // painted, from the atlas of make_detail_textures.py
        _ when mat.StartsWith("tex_") => ("Surface", mat[4..]),
        _ => ("Surface", "concrete"),
    };
}
