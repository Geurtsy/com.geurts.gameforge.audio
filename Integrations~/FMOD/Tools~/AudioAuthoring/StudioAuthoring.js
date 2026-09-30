// Geurts Audio authoring protocol 1.0.0. Fixed code; all caller values are parsed JSON data.
(function () {
    function read(path) {
        var file = studio.system.getFile(path);
        if (!file.open(studio.system.openMode.ReadOnly)) throw new Error("Cannot read job data");
        var text = file.readText(file.size()); file.close(); return JSON.parse(text.replace(/^\uFEFF/, ""));
    }
    function write(path, value) {
        var file = studio.system.getFile(path);
        if (!file.open(studio.system.openMode.WriteOnly)) throw new Error("Cannot write job result");
        if (file.writeText(JSON.stringify(value, null, 2)) < 0) throw new Error("Cannot write job result");
        file.close();
    }
    function conflict(message) { throw new Error("AUTHORING_CONFLICT: " + message); }
    function guidList(objects) { return objects.map(function (o) { return o.id; }).sort(); }
    function mixState(snapshot) {
        return { path: snapshot.getPath(), behavior: snapshot.behavior, banks: guidList(snapshot.banks),
            properties: snapshot.snapshotProperties.map(function (p) { return { guid: p.id, object: p.automatableObject.id, property: p.propertyName, value: p.value }; }).sort(function (a, b) { return a.guid < b.guid ? -1 : 1; }),
            envelopes: snapshot.automatableProperties.modulators.map(function (m) { return { guid: m.id, property: m.nameOfPropertyBeingModulated, initial: m.initialValue, attack: m.attackTime, hold: m.holdTime, decay: m.decayTime, peak: m.peakValue, sustain: m.sustainValue, release: m.releaseTime, final: m.finalValue }; }) };
    }
    function snapshot(event, sound) {
        var spatializer = event.masterTrack.mixerGroup.effectChain.effects.filter(function (e) { return e.isOfType("SpatialiserEffect"); })[0];
        var state = {
            path: event.getPath(), spatial: event.is3D(), oneShot: event.isOneShot(),
            min: event.automatableProperties.minimumDistance, max: event.automatableProperties.maximumDistance,
            doppler: event.automatableProperties.dopplerEnabled,
            rolloff: spatializer ? spatializer.distanceRolloffType : null,
            banks: guidList(event.banks), masters: guidList(event.mixerInput.masters),
            source: sound.audioFile.id, start: sound.start, length: sound.length, looping: sound.looping,
            track: sound.audioTrack.id, volume: sound.volume, pitch: sound.pitch
        };
        var envelope = event.masterTrack.mixerGroup.modulators.filter(function (m) { return m.isOfType("ADSRModulator") && m.nameOfPropertyBeingModulated === "volume"; });
        if (envelope.length) state.envelope = envelope.map(function (m) { return { guid: m.id, initial: m.initialValue, attack: m.attackTime, hold: m.holdTime, decay: m.decayTime, peak: m.peakValue, sustain: m.sustainValue, release: m.releaseTime, final: m.finalValue }; });
        return state;
    }
    function folderFor(path) {
        var parts = path.substring(7).split("/"); parts.pop();
        var folder = studio.project.workspace.masterEventFolder;
        parts.forEach(function (name) {
            var matches = folder.items.filter(function (item) { return item.name === name; });
            if (matches.length > 1 || (matches.length === 1 && !matches[0].isOfType("EventFolder"))) conflict("Folder target is occupied: " + name);
            if (matches.length) folder = matches[0];
            else { var next = studio.project.create("EventFolder"); next.name = name; next.folder = folder; folder = next; }
        });
        return folder;
    }
    var job = read("geurts-audio-job.json"), result = { schemaVersion: 1, jobId: job.jobId, outcome: "Failed", errors: [] };
    try {
        var recipe = job.recipe;
        var index = job.index || { schemaVersion: 1, recipes: {}, banks: {}, vcas: {} };
        var previous = index.recipes[recipe.recipeId];
        var target = studio.project.lookup(recipe.eventPath);
        var event = previous ? studio.project.lookup(previous.eventGuid) : null;
        var sound = previous ? studio.project.lookup(previous.soundGuid) : null;
        var duck = studio.project.lookup("snapshot:/GeurtsDialogueDuck");
        if (index.mixSnapshot) {
            if (!duck || duck.id !== index.mixSnapshot.guid || JSON.stringify(mixState(duck)) !== JSON.stringify(index.mixSnapshot.state)) conflict("Owned dialogue duck snapshot was changed or removed.");
        } else if (duck) conflict("An unowned dialogue duck snapshot occupies the destination.");
        var mixBank = studio.project.lookup("bank:/GeurtsMix");
        if (mixBank && index.banks.GeurtsMix !== mixBank.id) conflict("The GeurtsMix bank is unowned.");
        if (previous) {
            if (!event || !sound || JSON.stringify(snapshot(event, sound)) !== JSON.stringify(previous.state)) conflict("Owned fields changed or native objects are missing; manual changes were preserved.");
            if (previous.loop) {
                var oldRegion = studio.project.lookup(previous.loopGuid);
                if (!oldRegion || oldRegion.position !== 0 || oldRegion.length !== previous.state.length || oldRegion.looping !== studio.project.regionLoopMode.Looping) conflict("The owned loop region was manually changed.");
            }
            if (target && target.id !== event.id) conflict("Event destination is occupied.");
        } else if (target) conflict("An unowned event already occupies " + recipe.eventPath);
        var bank = studio.project.lookup("bank:/" + recipe.bankName);
        if (bank && index.banks[recipe.bankName] !== bank.id) conflict("The content bank is not owned by this tool.");
        var categories = ["Master", "Music", "SoundEffects", "Ambience", "Interface", "Dialogue"];
        categories.forEach(function (category) {
            var vca = studio.project.lookup("vca:/Geurts" + category);
            if (vca && index.vcas[category] !== vca.id) conflict("Unowned mix VCA: " + category);
            if (index.vcas[category] && (!vca || vca.id !== index.vcas[category])) conflict("Owned mix VCA was moved or removed: " + category);
            if (vca && (vca.volume !== 0 || JSON.stringify(guidList(vca.masters)) !== JSON.stringify(category === "Master" ? [] : [index.vcas.Master]))) conflict("Owned mix VCA gain or hierarchy was manually changed: " + category);
        });
        result.phase = "Validated";
        result.outcome = previous && previous.planHash === job.planHash && previous.state.envelope && index.mixSnapshot ? "Unchanged" : "Validated";
        if (job.operation === "Apply" && result.outcome !== "Unchanged") {
            if (!bank) { bank = studio.project.create("Bank"); bank.name = recipe.bankName; index.banks[recipe.bankName] = bank.id; }
            categories.forEach(function (category) {
                if (!index.vcas[category]) { var vca = studio.project.create("MixerVCA"); vca.name = "Geurts" + category; index.vcas[category] = vca.id; }
            });
            var master = studio.project.lookup(index.vcas.Master);
            categories.forEach(function (category) {
                if (category === "Master") return;
                var vca = studio.project.lookup(index.vcas[category]);
                if (vca.masters.length === 0) vca.relationships.masters.add(master);
            });
            if (!duck) {
                if (!mixBank) { mixBank = studio.project.create("Bank"); mixBank.name = "GeurtsMix"; index.banks.GeurtsMix = mixBank.id; }
                duck = studio.project.create("Snapshot"); duck.name = "GeurtsDialogueDuck"; duck.relationships.banks.add(mixBank);
                [{ category: "Music", volume: -6 }, { category: "Ambience", volume: -3 }].forEach(function (setting) {
                    var vca = studio.project.lookup(index.vcas[setting.category]);
                    var property = studio.project.create("SnapshotProperty"); property.snapshot = duck; property.automatableObject = vca; property.propertyName = "volume"; property.value = setting.volume;
                    var snapshotTrack = studio.project.create("SnapshotTrack"); snapshotTrack.snapshot = duck; snapshotTrack.mixerStrip = vca;
                    if (!property.isValid || !snapshotTrack.isValid) throw new Error("AUTHORING_FAILED: invalid snapshot routing");
                });
                var envelope = duck.automatableProperties.addModulator("ADSRModulator", "snapshotIntensity");
                envelope.initialValue = 0; envelope.attackTime = 100; envelope.holdTime = 0; envelope.decayTime = 0;
                envelope.peakValue = 100; envelope.sustainValue = 100; envelope.releaseTime = 350; envelope.finalValue = 0;
                index.mixSnapshot = { guid: duck.id, bankGuid: mixBank.id, state: mixState(duck) };
            }
            var spatial = recipe.template === "AttachedLoop" || recipe.template === "PositionalOneShot";
            var loop = recipe.playback.loop;
            if (previous && (event.is3D() !== spatial || previous.loop !== loop)) conflict("Changing spatial or loop structure requires a new recipe identity.");
            var asset = studio.project.importAudioFile(job.sourcePaths[0]);
            if (!asset || !(asset.length > 0)) throw new Error("AUTHORING_FAILED: supplied recording could not be imported");
            if (!event) {
                event = studio.project.workspace.addEvent(recipe.eventPath.split("/").pop(), spatial);
                var track = event.addGroupTrack("Geurts Recording");
                sound = track.addSound(event.timeline, "SingleSound", 0, asset.length);
                if (loop) {
                    var marker = event.addMarkerTrack().addRegion(0, asset.length, "Geurts Loop", studio.project.regionLoopMode.Looping);
                    result.loopGuid = marker.id;
                }
            }
            event.folder = folderFor(recipe.eventPath); event.name = recipe.eventPath.split("/").pop();
            sound.audioFile = asset; sound.length = asset.length;
            if (!previous || !previous.state.envelope) {
                var release = event.masterTrack.mixerGroup.addModulator("ADSRModulator", "volume");
                release.initialValue = 0; release.attackTime = 0; release.holdTime = 0; release.decayTime = 0;
                release.peakValue = 0; release.sustainValue = 0; release.releaseTime = 100; release.finalValue = -80;
            }
            if (loop && previous && previous.loopGuid) {
                var region = studio.project.lookup(previous.loopGuid);
                if (!region) conflict("The owned loop region is missing.");
                region.length = asset.length;
            }
            if (event.banks.length === 0) event.relationships.banks.add(bank);
            else if (event.banks.length !== 1 || event.banks[0].id !== bank.id) conflict("Changing the owned bank requires an explicit content migration.");
            var categoryVca = studio.project.lookup(index.vcas[recipe.category]);
            if (event.mixerInput.masters.length === 0) event.mixerInput.relationships.masters.add(categoryVca);
            else if (event.mixerInput.masters.length !== 1 || event.mixerInput.masters[0].id !== categoryVca.id) conflict("Changing category routing requires an explicit content migration.");
            event.automatableProperties.dopplerEnabled = false;
            if (spatial) {
                event.automatableProperties.minimumDistance = recipe.spatial.minimumDistanceMetres;
                event.automatableProperties.maximumDistance = recipe.spatial.maximumDistanceMetres;
                var effect = event.masterTrack.mixerGroup.effectChain.effects.filter(function (e) { return e.isOfType("SpatialiserEffect"); })[0];
                effect.distanceRolloffType = studio.project.distanceRolloffType.InverseTapered;
            }
            if (event.is3D() !== spatial || event.isOneShot() === loop) throw new Error("AUTHORING_FAILED: generated metadata does not match requested mode");
            if (!studio.project.save()) throw new Error("AUTHORING_FAILED: native save failed; partial work may remain");
            index.recipes[recipe.recipeId] = { eventGuid: event.id, soundGuid: sound.id, bankGuid: bank.id, assetGuid: asset.id,
                loop: loop, loopGuid: result.loopGuid || (previous && previous.loopGuid) || null,
                planHash: job.planHash, sourceHashes: job.sourceHashes, recipe: recipe, templateVersion: recipe.templateVersion, state: snapshot(event, sound) };
            result.outcome = "Applied"; result.phase = "AuthoringApplied";
        }
        if (job.operation === "Apply" && result.outcome === "Unchanged") index.recipes[recipe.recipeId].recipe = recipe;
        if (event) result.event = { guid: event.id, path: event.getPath(), spatial: event.is3D(), oneShot: event.isOneShot(), bank: recipe.bankName };
        result.bankNames = studio.project.model.Bank.findInstances().map(function (b) { return b.name; });
        result.customBuildDirectory = studio.project.workspace.builtBanksOutputDirectory;
        if (job.operation === "Build") Object.keys(index.recipes).forEach(function (key) {
            var owned = index.recipes[key], ownedEvent = studio.project.lookup(owned.eventGuid), ownedSound = studio.project.lookup(owned.soundGuid);
            if (!ownedEvent || !ownedSound || JSON.stringify(snapshot(ownedEvent, ownedSound)) !== JSON.stringify(owned.state)) conflict("Another owned recipe has native drift: " + key);
            if (owned.loop) {
                var ownedRegion = studio.project.lookup(owned.loopGuid);
                if (!ownedRegion || ownedRegion.position !== 0 || ownedRegion.length !== owned.state.length || ownedRegion.looping !== studio.project.regionLoopMode.Looping) conflict("Another owned loop region has native drift: " + key);
            }
        });
        result.index = index;
        write("geurts-audio-result.json", result);
    } catch (error) {
        result.errors.push(String(error)); write("geurts-audio-result.json", result); throw error;
    }
}());
