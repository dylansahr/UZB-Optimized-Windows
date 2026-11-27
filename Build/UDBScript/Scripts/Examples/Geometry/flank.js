

`#version 4`;

`#name Flank Linedefs`;

`#description Flanks the selected linedefs with newly created linedefs at both ends. Texture changes are only applied to 1-sided lines`;

`#scriptoptions 

width
{
    description = "Width of the flanks";
    type = 0;
    default = 16;
}

texture
{
    description = "Texture";
    type = 6;
}

offset
{
    description = "Texture offset";
    type = 0;
    default = 0;
}

fixoriginaloffset
{
    description = "Fix original offset";
    type = 3;
    default = true;
}
`;

let lines = UDB.Map.getSelectedOrHighlightedLinedefs();

if(lines.length == 0)
    UDB.die('No linedefs selcted or highlighted');

lines.forEach(ld => {
    if(ld.length < UDB.ScriptOptions.width * 2)
        UDB.die(ld + ' is too short to flank');

    let length = 1.0 / ld.length * UDB.ScriptOptions.width;

    let origoffset = ld.front.offsetX;

    let vertices = [ ld.start, ld.end ];

    let v1 = ld.line.getCoordinatesAt(1.0 - length);
    let v2 = ld.line.getCoordinatesAt(length);

    ld.marked = true;

    ld.split(v1);
    ld.split(v2);
    
    if(ld.back == null && UDB.ScriptOptions.texture != '')
    {
        UDB.Map.getMarkedLinedefs().forEach(ld => {
            if(vertices.includes(ld.start) || vertices.includes(ld.end))
            {
                ld.front.middleTexture = UDB.ScriptOptions.texture;
                ld.front.offsetX = UDB.ScriptOptions.offset;
            }
            else if(UDB.ScriptOptions.fixoriginaloffset)
            {
                ld.front.offsetX = origoffset + UDB.ScriptOptions.width;
            }
        });
    }

    UDB.Map.clearAllMarks();
});