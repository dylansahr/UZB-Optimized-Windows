
`#version 4`;

`#name Delete Sector Tag`;

`#description Deletes a tag from the selected sectors (or all sectors if no sectors are selected)`;

let sectors = UDB.Map.getSelectedSectors();

if(sectors.length == 0)
    sectors = UDB.Map.getSectors();

let qo = new UDB.QueryOptions();
qo.addOption('tag', 'Tag to delete', 1, 0);

if(!qo.query())
    UDB.die('Script aborted');

if(qo.options.tag == 0)
    UDB.die("Tag can't be 0");

sectors.forEach(s => s.removeTag(qo.options.tag));
