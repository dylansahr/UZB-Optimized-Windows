

`#version 4`;

`#name Bevel Linedefs`;

`#description Bevels linedefs at their shared vertices. Only works when the vertices have only two linedefs connected`;

`#scriptoptions

size
{
    description = "Bevel size";
    type = 0;
    default = 32;
}
`;

let lines = UDB.Map.getSelectedLinedefs();

if(lines.length < 2)
    UDB.die('You need to select at least 2 connected linedefs');

let vertices = new Set();

lines.forEach(ld => [ ld.start, ld.end ].forEach(v => {
        let vertexlines = v.getLinedefs();

        if(vertexlines.length == 2 && vertexlines.every(ld2 => ld2.selected))
            vertices.add(v);
    })
);

vertices.forEach(v => {
    v.getLinedefs().forEach(ld => {
        if(ld.start == v)
            ld.split(ld.line.getCoordinatesAt(1.0 / ld.length * UDB.ScriptOptions.size));
        else
            ld.split(ld.line.getCoordinatesAt(1.0 - (1.0 / ld.length * UDB.ScriptOptions.size)));
    });

    let ld = v.getLinedefs()[0];

    if(ld.start == v)
        v.join(ld.end);
    else
        v.join(ld.start);
});