
`#version 4`;

`#name Draw Voodoo Doll Closet`;

`#description Draws a voodoo doll closet from the mouse cursor's position. Requires Boom actions. If linedefs are selected when the script is run, those linedefs will have actions assigned that unblock the voodoo doll: if they have a SW1/SW2 texture a S1 action will be applied, if they are double-sided a W1 action will be applied.`;

`#scriptoptions

length
{
	description = "Length of closet";
	default = 256;
	type = 0; // Integer
}

direction
{
	description = "Direction of closet";
	default = 0;
	type = 11; // Enum
	enumvalues {
		0 = "North";
		1 = "East";
		2 = "South";
		3 = "West";
	}
}

inactive
{
	description = "Start inactive";
	default = "True";
	type = 3; // Boolean
}

looping
{
	description = "Looping";
	default = "False";
	type = 3; // Boolean
}
`;

if(UDB.ScriptOptions.length < 96)
	throw 'Voodoo doll closet has to be at least 96 map units long!';

let basepos = UDB.Map.snappedToGrid(UDB.Map.mousePosition);

let closetwidth = 64;

let triggerlines = UDB.Map.getSelectedLinedefs();

let numnewtags = 1;
let newtagindex = 0;

if(UDB.ScriptOptions.inactive)
	numnewtags++;

if(UDB.ScriptOptions.looping)
	numnewtags++;

let tags = UDB.Map.getMultipleNewTags(numnewtags);

var p = new Pen();

p.setAngle(90 * UDB.ScriptOptions.direction).moveTo(basepos).drawVertex()
.moveForward(UDB.ScriptOptions.length).drawVertex().turnRight()
.moveForward(closetwidth).drawVertex().turnRight()
.moveForward(UDB.ScriptOptions.length).drawVertex();

if(!p.finishDrawing(true))
	throw "Something went wrong while drawing!";

let sector = UDB.Map.getMarkedSectors()[0];
sector.tag = tags[newtagindex];
sector.floorHeight = 0;
sector.ceilingHeight = 56;

p.setAngle(90 * UDB.ScriptOptions.direction).moveTo(basepos).drawVertex()
.moveForward(32).drawVertex();

if(!p.finishDrawing())
	throw 'Something went wrong while drawing!';

let carryline = UDB.Map.getMarkedLinedefs()[0];
carryline.action = 252;
carryline.tag = tags[newtagindex];

newtagindex++;

if(UDB.ScriptOptions.inactive)
{
	p.setAngle(90 * UDB.ScriptOptions.direction).moveTo(basepos)
	.moveForward(64).turnRight().moveForward(16).drawVertex()
	.turnRight().moveForward(8).drawVertex()
	.turnLeft().moveForward(closetwidth - 32).drawVertex();
	
	if(!p.finishDrawing(true))
		throw "Something went wrong while drawing!";
	
	sector = UDB.Map.getMarkedSectors()[0];
	sector.tag = tags[newtagindex];
	sector.floorHeight = 0;
	sector.ceilingHeight = 55;

	triggerlines.forEach(tl => {
			if(	tl.front.upperTexture.startsWith('SW1') || tl.front.upperTexture.startsWith('SW2') ||
				tl.front.middleTexture.startsWith('SW1') || tl.front.middleTexture.startsWith('SW2') ||
				tl.front.lowerTexture.startsWith('SW1') || tl.front.lowerTexture.startsWith('SW2')
				)
			{
				tl.action = 166;
				tl.tag = tags[newtagindex];
			}
			else if(tl.back != null)
			{
				tl.action = 40;
				tl.tag = tags[newtagindex];
			}
	});

	newtagindex++;
}

if(UDB.ScriptOptions.looping)
{
	p.setAngle(90 * UDB.ScriptOptions.direction).moveTo(basepos)
	.moveForward(32).turnRight().moveForward(8).drawVertex()
	.moveForward(closetwidth - 16).drawVertex();

	if(!p.finishDrawing())
		throw 'Something went wrong while drawing!';
	
	let line = UDB.Map.getMarkedLinedefs(true)[0];
	line.tag = tags[newtagindex];
	
	p.setAngle(90 * UDB.ScriptOptions.direction)
	.moveTo(basepos)
	.moveForward(UDB.ScriptOptions.length - 32).turnRight().moveForward(8).drawVertex()
	.moveForward(closetwidth - 16).drawVertex();
	
	if(!p.finishDrawing())
		throw 'Something went wrong while drawing!';
	
	line = UDB.Map.getMarkedLinedefs(true)[0];
	line.action = 263;
	line.tag = tags[newtagindex];
}

let newpos = new UDB.Vector2D(32, 32).getRotated(UDB.Angle2D.doomToReal(-90 * UDB.ScriptOptions.direction - 90)) + basepos;

let playerthings = UDB.Map.getThings().filter(o => o.type == 1);

if(playerthings.length > 0)
{
	let pt = playerthings.sort((a, b) => b.index - a.index)[0];

	let oldpos = pt.position;
	let oldangle = pt.angle;
	
	pt.position = newpos;
	pt.snapToAccuracy();

	let t = UDB.Map.createThing(oldpos, 1);
	t.angle = oldangle;
}
else
{
	let t = UDB.Map.createThing(newpos, 1);
	t.snapToAccuracy();
}