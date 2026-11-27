
`#version 4`;

`#name Create PolyObject`;

`#description Creates a poliyobject from a selected line. The anchor will be placed at the mouse cursor.`;

`#scriptoptions

startspottype
{
	description = "Start spot type";
	type = 11;
	default = 9301;
	enumvalues {
		9301 = "Regular";
		9302 = "Crushing";
		9303 = "Hurts to touch";
	}
}
`;

if(!UDB.Map.mousePosition.isFinite())
	UDB.die('Mouse cursor is not at a valid map position');

var cursorpos = UDB.Map.snappedToGrid(UDB.Map.mousePosition);

var polyobjectnumber = -1;

var lines = UDB.Map.getSelectedLinedefs();

if(lines.length != 1)
	throw 'You have to select exactly 1 line';

var usednumbers = []

UDB.Map.getThings().filter(o => o.type >= 9300 && o.type <= 9303).forEach(o => {
		usednumbers.push(o.angle);
});

for(var i=1; i < 360; i++) {
	if(!usednumbers.includes(i)) {
		polyobjectnumber = i;
		break;
	}
}

if(polyobjectnumber == -1)
	throw 'No free Polyobject numbers!';

lines[0].action = 1;
lines[0].args[0] = polyobjectnumber;
var anchorpos = lines[0].line.getCoordinatesAt(0.5);

var t = UDB.Map.createThing(cursorpos, UDB.ScriptOptions.startspottype);
t.angle = polyobjectnumber;

t = UDB.Map.createThing(anchorpos, 9300);
t.angle = polyobjectnumber