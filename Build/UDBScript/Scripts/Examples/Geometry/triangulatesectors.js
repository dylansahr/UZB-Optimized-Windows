
`#version 4`;
`#name Triangulate Sectors`;
`#description Triangulates the selected or highlighted sectors into new sectors. Note that the triangulation will not "be beautiful", and that the sectors with islands may cause problems.`;

let sectors = UDB.Map.getSelectedOrHighlightedSectors();

if(sectors.length == 0)
    UDB.die('No sectors selected or highlighted');

sectors.forEach(s => s.getTriangles().forEach(t => UDB.Map.drawLines([...t, t[0]])));