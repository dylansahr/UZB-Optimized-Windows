
`#version 4`;

`#name Make Door`;

`#description Creates a door from a selected sector. Functionality is the same as the built-in "make door" action.`;

`#scriptoptions

doortexture {
    description = "Door texture";
    default = "BIGDOOR2";
    type = 6;
}

doortrack {
    description = "Door track texture";
    default = "DOORTRAK";
    type = 6;
}

ceilingtexture {
    description = "Door ceiling texture";
    default = "FLAT20";
    type = 7;
}

`;

let sectors = UDB.Map.getSelectedOrHighlightedSectors();

if(sectors.length == 0)
    UDB.die('You need to select at least one sector!');

sectors.forEach(s => {
    s.ceilingHeight = s.floorHeight;
    s.ceilingTexture = UDB.ScriptOptions.ceilingtexture;

    s.getSidedefs().forEach(sd => {
        if(sd.other == null)
        {
            sd.middleTexture = UDB.ScriptOptions.doortrack;

            if(UDB.Map.isUDMF)
                sd.line.flags.dontpegbottom = true;
            else
                sd.line.flags['16'] = true;
        }
        else
        {
            if(sd.isFront)
                sd.line.flip();

            sd.other.upperTexture = UDB.ScriptOptions.doortexture;

            if(UDB.Map.isDoom)
                sd.line.action = 1;
            else
            {
                sd.line.action = 12;
                sd.line.args[0] = 0;
                sd.line.args[1] = 16;
                sd.line.args[2] = 150;
                sd.line.args[3] = 0;
                
                if(UDB.Map.isHexen)
                {
                    sd.line.activate = 1024;
                    sd.line.flags['512'] = true;
                    sd.line.flags['8192'] = true;
                }
                else
                {
                    sd.line.flags.repeatspecial = true;
                    sd.line.flags.playeruse = true;
                    sd.line.flags.monsteruse = true;
                }
            }
        }
    });
});