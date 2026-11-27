
`#version 4`;

`#name Apply textures to selected surfaces`;

`#description Applies GFZFLR02 to the selected floors/ceilings, and GFZROCK to the selected upper/middle/lower sidedefs. Mostly useful in visual mode`;

let elements = UDB.Map.getSelectedOrHighlightedSectors().concat(UDB.Map.getSidedefsFromSelectedOrHighlightedLinedefs());

elements.filter(e => {
    if( elements.length == 1 ||
        (e instanceof UDB.Sector && (e.floorSelected || e.ceilingSelected)) ||
        (e instanceof UDB.Sidedef && (e.upperSelected || e.middleSelected || e.lowerSelected))
    ) return true;
    return false;
}).forEach(e => {
    if(e instanceof UDB.Sector)
    {
        if(e.floorSelected || e.floorHighlighted)
            e.floorTexture = 'GFZFLR02';

        if(e.ceilingSelected || e.ceilingHighlighted)
            e.ceilingTexture = 'GFZFLR02';
    }
    else if(e instanceof UDB.Sidedef)
    {
        if(e.lowerSelected || e.lowerHighlighted)
            e.lowerTexture = 'GFZROCK';

        if(e.middleSelected || e.middleHighlighted)
            e.middleTexture = 'GFZROCK';

        if(e.upperSelected || e.upperHighlighted)
            e.upperTexture = 'GFZROCK';
    }
});