
`#version 4`;

`#name Randomize Selection Order`;

`#description Randomize the selection order of the selected map elements.`;

let elements = [
    ...UDB.Map.getSelectedThings(),
    ...UDB.Map.getSelectedVertices(),
    ...UDB.Map.getSelectedLinedefs(),
    ...UDB.Map.getSelectedSectors()
];

UDB.Map.clearAllSelected();

while(elements.length > 0)
{
    let index = Math.floor(Math.random() * elements.length);

    elements[index].selected = true;

    elements.splice(index, 1);
}