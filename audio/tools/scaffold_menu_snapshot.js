// Creates snapshot:/Menu, the filter world audio plays through while a screen holds the run. It pulls
// the band A low-pass of the bus:/World Multiband EQ (the one snapshot:/LowHealth also uses) and the
// bus:/Reverb return's high cut down to the same cutoff, so the dry and wet world both darken.
// Music and UI buses are untouched. An AHDSR on the intensity fades it in and out.
// Idempotent: the snapshot, each scope and the envelope are created only when absent, and a value
// the owner has already set is never overwritten.
//
// Lives outside audio/fmod/Scripts/: Studio evaluates every script there on each project load.
// Run only while FMOD Studio is closed: the CLI discards the open GUI's unsaved-changes backup.
// fmodstudiocl -script audio/tools/scaffold_menu_snapshot.js audio/fmod/Astronomical.fspro

var project = studio.project;
var mixer = project.workspace.mixer;

var cutoff = 1000;
var attackMs = 200;
var releaseMs = 400;

function required(path) {
    var found = project.lookup(path);
    if (!found) throw new Error(path + " is missing");
    return found;
}

function effectOf(bus, entity) {
    var found = bus.effectChain.effects.filter(function (effect) { return effect.entity === entity; })[0];
    if (!found) throw new Error(bus.getPath() + " has no " + entity);
    return found;
}

var world = required("bus:/World");
var reverb = required("bus:/Reverb");
var worldEq = effectOf(world, "MultibandEqEffect");
var reverbEffect = effectOf(reverb, "SFXReverbEffect");

var menu = project.lookup("snapshot:/Menu");
if (!menu) {
    menu = project.create("Snapshot");
    menu.name = "Menu";
    mixer.snapshotList.relationships.items.add(menu);
    console.log("created snapshot:/Menu");
}

function scope(target, propertyName, value, label) {
    var scoped = menu.snapshotProperties.some(function (property) {
        return property.automatableObject.id === target.id && property.propertyName === propertyName;
    });
    if (scoped) return;
    var property = project.create("SnapshotProperty");
    property.propertyName = propertyName;
    property.value = value;
    property.snapshot = menu;
    property.automatableObject = target;
    console.log("scoped " + label + " into snapshot:/Menu at " + value);
}

function ensureSnapshotTrack(strip) {
    var present = menu.snapshotTracks.some(function (track) { return track.mixerStrip.id === strip.id; });
    if (present) return;
    var track = project.create("SnapshotTrack");
    track.snapshot = menu;
    track.mixerStrip = strip;
}

scope(worldEq, "frequencyA", cutoff, "the bus:/World Multiband EQ band A frequency");
scope(reverbEffect, "highCut", cutoff, "the bus:/Reverb high cut");
ensureSnapshotTrack(world);
ensureSnapshotTrack(reverb);

var hasEnvelope = menu.automatableProperties.modulators.some(function (modulator) {
    return modulator.entity === "ADSRModulator" && modulator.nameOfPropertyBeingModulated === "snapshotIntensity";
});
if (!hasEnvelope) {
    var envelope = menu.automatableProperties.addModulator("ADSRModulator", "snapshotIntensity");
    envelope.attackTime = attackMs;
    envelope.holdTime = 0;
    envelope.decayTime = 0;
    envelope.releaseTime = releaseMs;
    envelope.peakValue = 100;
    envelope.sustainValue = 100;
    console.log("added an AHDSR on snapshot:/Menu intensity, " + attackMs + " ms attack, " + releaseMs + " ms release");
}

if (!project.save()) throw new Error("project save failed");
console.log("saved " + project.filePath);
