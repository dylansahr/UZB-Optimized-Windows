
`#version 5`;

`#name Create PolyObjects`;

`#description Create polyobjects from one more more selected lines. If more than one line is selected, the first will be the parent polyobject and the others will be its children. The anchor will be placed at the mouse cursor.`;

if (!UDB.Map.mousePosition.isFinite())
	UDB.die('Mouse cursor is not at a valid map position');

const cursorPos = UDB.Map.snappedToGrid(UDB.Map.mousePosition);

const lines = UDB.Map.getSelectedLinedefs();

if (lines.length === 0)
	UDB.die('No linedefs selected');

const usedIDs = UDB.Map.getThings()
	.filter(t => t.type >= 760 && t.type <= 761)
	.map(t => t.tag);
const usedIDsSet = new Set(usedIDs);

let parentPolyobjectID = null;

lines.forEach(line => {
	let polyobjectID = 1;
	while (usedIDsSet.has(polyobjectID))
		polyobjectID++;

	usedIDsSet.add(polyobjectID);

	line.action = 20;
	line.args[0] = polyobjectID;
	const anchorPos = line.line.getCoordinatesAt(0.5);

	if (parentPolyobjectID === null)
		parentPolyobjectID = polyobjectID;
	else
		line.args[1] = parentPolyobjectID;

	const spawnPoint = UDB.Map.createThing(cursorPos, 761);
	spawnPoint.tag = polyobjectID;

	const anchor = UDB.Map.createThing(anchorPos, 760);
	anchor.tag = polyobjectID
});
