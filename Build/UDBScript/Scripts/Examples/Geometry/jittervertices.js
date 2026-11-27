
`#version 4`;

`#name Jitter Vertices`;

`#description Jitters the selected vertices. If no vertices are selected all vertices in the map are jittered. Does not make sure that the resulting geometry is still valid.`;

`#scriptoptions

min
{
    description = "Minimum jitter";
    default = 0;
    type = 1; // Integer
}

max
{
    description = "Maximum jitter";
    default = 16;
    type = 1; // Integer
}
`;

function getRandomValue(min, max)
{
    return (Math.floor(Math.random() * (max-min)) + min) * (Math.random() < 0.5 ? 1 : -1);
}

let vertices = UDB.Map.getSelectedVertices();

if(vertices.length == 0)
    vertices = UDB.Map.getVertices();

vertices.forEach(v => {
    v.position += [
        getRandomValue(UDB.ScriptOptions.min, UDB.ScriptOptions.max),
        getRandomValue(UDB.ScriptOptions.min, UDB.ScriptOptions.max),
    ];
});  