
`#version 4`;

`#name Select Connected Linedefs`;

`#description Recursively selects all linedefs that are connected to the currently selected linedef(s).`;

let lines = UDB.Map.getSelectedOrHighlightedLinedefs();

if(lines.length == 0)
    UDB.die('You have to select at least one linedef!');

let vertices_to_check = [];
let checked_vertices = [];

lines.forEach(ld => {
    if(!vertices_to_check.includes(ld.start))
        vertices_to_check.push(ld.start);

    if(!vertices_to_check.includes(ld.end))
        vertices_to_check.push(ld.end);
});

while(vertices_to_check.length != 0)
{
    let v = vertices_to_check.pop();

    checked_vertices.push(v);

    v.getLinedefs().forEach(ld => {
        ld.selected = true;

        if(!vertices_to_check.includes(ld.start) && !checked_vertices.includes(ld.start))
            vertices_to_check.push(ld.start);

        if(!vertices_to_check.includes(ld.end) && !checked_vertices.includes(ld.end))
            vertices_to_check.push(ld.end);
    });
}
