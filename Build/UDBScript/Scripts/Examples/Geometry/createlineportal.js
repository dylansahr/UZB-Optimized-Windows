
`#version 4`;

`#name Create Line Portal`;

`#description Creates a quick portal (line action 301) between the selected lines. Only works in UDMF. Only works when exactly two lines are selected. Both lines must have exactly the same length. Draws a sector at the back of the selected lines.`;

`#scriptoptions

depth
{
	description = "Depth of space behind portal";
	default = 64;
	type = 0; // Integer
}

texture
{
	description = "Filler texture";
	default = "FIREBLU1";
	type = 6; // Texture
}
`;

function drawPortalSector(line, depth)
{
    let origin = line.v1;

    let points = [
        new UDB.Vector2D(0, 0),
        new UDB.Vector2D(0, depth),
        new UDB.Vector2D(line.getLength(), depth),
        new UDB.Vector2D(line.getLength(), 0),
        new UDB.Vector2D(0, 0)
    ];

    for(let i=0; i < points.length; i++)
    {
        let v = points[i].getRotated(line.getAngle() - 90);
        points[i] = origin + v;
    }

    if(!UDB.Map.drawLines(points))
        throw 'Failed drawing space behind line ' + line;
    
    UDB.Map.getMarkedLinedefs().filter(ld => ld.back == null).forEach(ld => ld.front.middleTexture = UDB.ScriptOptions.texture)
}

if(!UDB.Map.isUDMF)
    throw 'This script only works in UDMF maps';

let lines = UDB.Map.getSelectedLinedefs();

if(lines.length != 2)
    throw 'You need to select exactly two lines';

if(lines[0].line.getLength() != lines[1].line.getLength())
    throw 'Both lines need to have the same length';

let newtag = UDB.Map.getNewTag();

lines[0].action = lines[1].action = 301;
for(let i=0; i <= 4; i++) lines[0].args[i] = lines[1].args[i] = 0;
lines[0].tag = lines[1].tag = newtag;

drawPortalSector(lines[0].line, UDB.ScriptOptions.depth);
drawPortalSector(lines[1].line, UDB.ScriptOptions.depth);