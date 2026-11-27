
`#version 4`;

`#name Flip Triangular Sectors`;

`#description Flips two selected triangular sectors, so that the connecting linedef is between the vertices that previously didn't share a linedef`;

let sectors = UDB.Map.getSelectedSectors();
let vertices = new Set();
let sharedline = null;

if(sectors.length != 2)
    UDB.die('You have to select exactly 2 sectors');

sectors.forEach(s => {
    let sidedefs = s.getSidedefs();

    if(sidedefs.length != 3)
        UDB.die(s + ' does not have exactly 3 sides');
    
    sidedefs.forEach(sd => {
        if(sd.other != null && sectors.includes(sd.sector) && sectors.includes(sd.other.sector))
            sharedline = sd.line;

        vertices.add(sd.line.start)
        vertices.add(sd.line.end)
    });
});

vertices.delete(sharedline.start);
vertices.delete(sharedline.end);

if(vertices.size != 2)
    UDB.die('Expected to find 2 vertices to draw the new line between, but got ' + vertices.size);

UDB.Map.mergeSectors(sectors);

UDB.Map.drawLines(Array.from(vertices, v => v.position));