
`#version 4`;

`#name Imps to Arch-Viles`;

`#description Turns all Imps that appear on UV into Arch-Viles. To make it a bit more fair for the player it also adds a health potion to the monster's position.`;

UDB.Map.getThings().filter(t => t.type == 3001 && ((UDB.Map.isUDMF && t.flags.skill5) || (!UDB.Map.isUDMF && t.flags['4']))).forEach(t => {
    let addav = false;
    let skillsum = 0;

    if(UDB.Map.isUDMF)
    {
        for(let i=1; i <= 5; i++)
            if(t.flags['skill' + i])
                skillsum++;
    }
    else
    {
        for(let i=0; i < 3; i++)
            if(t.flags[parseInt(1 << i)])
                skillsum++;
    }

    if(skillsum != 1)
        addav = true;
    
    let hp = UDB.Map.createThing(t.position, 2014);

    if(UDB.Map.isUDMF)
    {
        hp.flags.skill5 = true;
        for(let i=1; i <= 4; i++)
            hp.flags['skill' + i] = false;
    }
    else
    {
        hp.flags['4'] = true;
        hp.flags['1'] = hp.flags['2'] = false;
    }

    if(addav)
    {
        let av = UDB.Map.createThing(t.position);
        t.copyPropertiesTo(av);
		av.type = 64;

        if(UDB.Map.isUDMF)
        {
            t.flags.skill5 = false;
            for(let i=1; i <= 4; i++)
                av.flags['skill' + i] = false;
        }
        else
        {
            t.flags['4'] = false;
            av.flags['1'] = av.flags['2'] = false;
        }
    }
    else
    {
        t.type = 64;
    }
});
