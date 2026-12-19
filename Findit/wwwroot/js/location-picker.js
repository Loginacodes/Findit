// Building -> Floor/Room dropdowns (used by ReportLost and ReportFound)
//
// The page renders ONE list with every floor/room (each option knows its building
// through data-building). When the user picks a building, we keep only its rooms.
// The form posts LocationId (the floor/room dropdown), the building dropdown is only a filter.
(function () {
    var buildingSelect = document.getElementById('buildingSelect');
    var roomSelect = document.getElementById('locationSelect');
    if (!buildingSelect || !roomSelect) return;

    // copy of all rooms (skip the first "-- Select --" option)
    var allRooms = Array.from(roomSelect.options).slice(1).map(function (o) {
        return { value: o.value, text: o.text, building: o.dataset.building };
    });

    function fillRooms(selectedValue) {
        roomSelect.innerHTML = '';
        roomSelect.add(new Option('-- Select floor / room --', '0'));
        allRooms
            .filter(function (r) { return r.building === buildingSelect.value; })
            .forEach(function (r) {
                roomSelect.add(new Option(r.text, r.value, false, r.value === selectedValue));
            });
    }

    // after a failed validation the page reloads with a location already chosen:
    // select its building again so the form looks the same as before
    var current = roomSelect.value;
    var match = allRooms.find(function (r) { return r.value === current; });
    if (match) buildingSelect.value = match.building;

    fillRooms(current);
    buildingSelect.addEventListener('change', function () { fillRooms('0'); });
})();
