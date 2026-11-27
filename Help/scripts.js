function autoadjustheight(iframeid)
{
	var doc_height = document.getElementById(iframeid).contentWindow.document.body.scrollHeight;
	
	document.getElementById(iframeid).height = doc_height;
}

function ToggleSpoiler(t){
	var d = t.nextSibling.nextSibling;
	if (d.style.display != '') {
		d.style.display = '';
		t.value = 'Hide image';
	} else {
		d.style.display = 'none';
		t.value = 'Show image';
	}
}