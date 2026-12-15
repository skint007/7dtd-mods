"""The story POIs' text: item names, notes, audio log scripts and POI names, in one place.

`write_localization.py` turns this into rows of Config/Localization.csv (between the CG_STORY markers) and
`generate_logs.py` records the audio logs from LOGS with ElevenLabs. Keep the logs short: every character costs
credits.

The story (contested-ground/DESIGN.md, Story): Calder Ridge Aerobiology Laboratory worked on NIMBUS, an inhaled
treatment for brain injury whose carrier agent keeps nerve tissue firing. The program office that paid for it wanted a
variant that spreads by air and keeps a dead body moving (NB-7). A storm took the grid, a generator didn't start, the
aerosol chamber lost negative pressure and NB-7 went up the stack. The clinics saw the fevers and then the dead getting
up, the air stations tracked the cloud, and the team left through the evacuation sites, each with a piece of the
research, to the factions. The original strain (NB-0) stayed in the core with the project lead, Dr. Mara Quill, who
kept the radio going: she is the voice of the lab's broadcast (cgLabBroadcast, Story.cs).

The faction scientists are the ones Story.cs and the scientists' dialogs name, and the notes agree with what they say
of themselves: Dr. Amara Okafor (the public health team, pulled out of a quarantine tent by Whiteriver), Dr. Victor
Lang (deputy director, signed off on the aerosol program, took the data to the Duke), Dr. Priya Raman (process chemist,
went with the Free Traders) and "Doc" Silas Grey (night-shift tech who cleaned the tanks that leaked, the Bandits).
Brandt (the aerosol group), Petrakis (facilities) and Hart (missing) are lab staff who aren't faction scientists.
"""

LAB = "Calder Ridge"

# POI prefab -> name shown when you walk in
POIS = {
    "cg_story_clinic": "Calder Ridge Field Clinic",
    "cg_story_airstation": "Air Monitoring Station 14",
    "cg_story_evac": "Evacuation Point C",
    "cg_groundzero": "Calder Ridge Laboratory",
}

# item / block key -> (name, description)
ITEMS = {
    "cgStoryPatientFiles": ("Field Clinic Case Files",
        "The clinic's files on the first patients: temperatures, blood work and the times the dead got up. "
        "A faction scientist needs these for the cure."),
    "cgStoryAirFilters": ("Sampler Filter Cartridges",
        "Filter cartridges from the monitoring station's air sampler, grey with what the wind carried on the day of "
        "the leak. A faction scientist needs these for the cure."),
    "cgStoryLabDrives": ("Calder Ridge Hard Drives",
        "Hard drives the lab team carried out when they were evacuated: the research, or part of it. A faction "
        "scientist needs these for the cure."),
    "cgStoryOriginalStrain": ("Original Strain (NB-0)",
        "A sealed cold case from the core of the Calder Ridge lab: the agent as it was before the program office "
        "changed it. Every cure starts from this."),
    "cgStoryClinicRecords": ("Clinic Records Cabinet", "Where the field clinic kept its case files."),
    "cgStoryAirSampler": ("Sampler Analysis Bench", "Where the monitoring station's filter cartridges were analysed."),
    "cgStoryEvacCase": ("Lab Equipment Case", "A hard case the Calder Ridge team left at the evacuation point."),
    "cgStoryStrainFreezer": ("Freezer 4", "The core's sample freezer. It still runs."),
    "cgStoryCase": ("Team Member's Case", "Someone from the Calder Ridge lab left this behind."),
    "cgStoryCaseClinic": ("Dr. Okafor's Case", "Someone from the Calder Ridge lab left this behind."),
    "cgStoryCaseAir": ("Technician's Case", "Someone from the Calder Ridge lab left this behind."),
    "cgStoryCaseEvac": ("Dr. Brandt's Case", "Someone from the Calder Ridge lab left this behind."),
    "cgStoryCaseLab": ("Lab Team Member's Case", "Someone from the Calder Ridge lab left this behind."),
    "cgStoryCaseCore": ("Dr. Quill's Case", "Someone from the Calder Ridge lab left this behind."),
}

# other keys (settings, the HUD, the Play option) -> text
UI = {
    "cgStoryGroundZeroSpecials": "Ground zero specials",
    "cgStoryGroundZeroSpecialsTooltip": "How often specials breed at ground zero, the Calder Ridge lab, while players are inside. 0% stops them. Default: 100%.",
    "cgStoryThickAirName": "Thick Air",
    "cgStoryThickAirDesc": "The agent hangs thick in the air here. The dead that breathe it come back wrong.",
    "cgStoryContextPlay": "Play",
}

# note id -> (title, text). "\n" is a line break in game.
NOTES = {
    "Clinic01": ("Triage Board",
        "Day 2. 41 in. Fevers, all from out past the ridge road.\n"
        "Day 3. 112 in. Fevers break on their own after a day. Nobody knows why.\n"
        "Day 4. Mrs. Alvarez died at 3:10 am. At 3:40 she sat up. Orderly Kim bitten.\n"
        "Day 5. We carry the dead out back and lock the shed. DO NOT OPEN THE SHED."),
    "Clinic02": ("Letter from Calder Ridge",
        "To the clinic staff,\n\n"
        "You were told this is a fever. It isn't. Everyone who breathed the air after Tuesday carries it, you and me "
        "included. It stays quiet in the living and it wakes in the dead. If a patient dies, destroy the brain. That is "
        "the only thing that stops it.\n\n"
        "I'm sorry I can't put more on paper.\n"
        "Dr. Amara Okafor, public health team, Calder Ridge"),
    "Clinic03": ("Supply Request",
        "We need body bags, restraints and a bone saw, not more saline.\n\n"
        "The lab sent a courier for our blood samples today. He wore a mask the whole time. None of us had one."),
    "Air01": ("Sensor Printout",
        "AQ-14, particulate channel 3, Tuesday.\n"
        "06:00  0.2\n06:20  0.3\n06:40  41.7  SENSOR FAULT?\n07:00  188.0\n07:20  190.4\n"
        "Wind WSW 22 kph.\n\n"
        "In pen: Not a fault. Same reading at AQ-11 and AQ-9, downwind, each about an hour later."),
    "Air02": ("Order from the Program Office",
        "To all monitoring stations: a routine calibration event is under way at Calder Ridge. Stations are to be "
        "powered down and their data purged. Do not contact the county.\n\n"
        "In pen underneath: I kept the filters."),
    "Air03": ("Technician's Notebook",
        "The filters from Tuesday are grey with it. Under the scope it looks like pollen with a hook on it. It's built "
        "to ride the wind.\n\n"
        "Fourteen stations, and it crossed every one of them in four days. Nobody builds something like that by "
        "accident."),
    "Evac01": ("Evacuation Manifest",
        "Calder Ridge staff, Evacuation Point C.\n"
        "Bus 1: admin and families.\n"
        "Bus 2: Dr. E. Brandt, aerosol group, 6 staff, cold boxes 1-3.\n"
        "Car: Dr. V. Lang, deputy director, drive copies.\n"
        "Truck 4: Dr. P. Raman, process chemistry; S. Petrakis, facilities; S. Grey, night shift.\n"
        "Dr. A. Okafor, public health: at field clinic three.\n"
        "Dr. M. Quill: stayed on site.\n"
        "Dr. L. Hart: not accounted for."),
    "Evac02": ("Command Post Order",
        "No one from the lab leaves this site without the program office's say-so. Hard drives and samples are to be "
        "handed to the military liaison.\n\n"
        "In pen: The liaison never came. The drives are in the case upstairs."),
    "Evac03": ("Letter from Dr. Brandt",
        "Lena,\n\n"
        "If you find this, we're splitting up. Victor took his copies of the drives to the man with the most guns, "
        "which is Victor all over. Priya went with the traders' convoy. Whiteriver's people got Amara out of the "
        "clinic. Silas from the night shift just walked off with some rough-looking types and didn't look back. I'm "
        "staying with what's left here until someone comes for it.\n\n"
        "Each of us took a piece of the work. None of us can finish it alone. That was Mara's idea. She said nobody "
        "should own the cure.\n"
        "Elias"),
    "Lab01": ("Project NIMBUS Summary",
        "NIMBUS is an inhaled treatment for brain injury. Its carrier agent settles in nerve tissue and keeps damaged "
        "neurons firing while they repair.\n\n"
        "Phase two result: subjects who had been brain-dead for hours showed motor activity. We are calling this "
        "restoration."),
    "Lab02": ("Program Office Addendum (Sealed)",
        "Phase two motor activity in deceased subjects is of strategic interest.\n\n"
        "Develop a variant that passes person to person through the air and survives outdoors for weeks. Designate "
        "it NB-7. Treatment work continues as cover.\n\n"
        "Countersigned: V. Lang, deputy director"),
    "Lab03": ("Incident Report",
        "Tuesday, 02:14. The storm took the grid. Generator 2 did not start. Chamber B lost negative pressure for 41 "
        "minutes. Exhaust filter bank 3 was out for service. NB-7 vented through the main stack. Wind WSW. Night "
        "shift (S. Grey) reported Chamber B's seals weeping at 01:50 and was told to mop it up.\n\n"
        "I asked for that filter bank back in service three times.\n"
        "S. Petrakis, facilities"),
    "Lab04": ("Note on Freezer 4",
        "Freezer 4 holds NB-0, the original strain, from before the program office touched it. Every cure starts from "
        "here.\n\n"
        "I sent the team out with the pieces, and I'll keep the radio going as long as the generator holds. If you "
        "came this far, take it to whoever will give it away.\n"
        "Mara Quill"),
}

# log id -> (title, voice, text). Voices are ElevenLabs premade voices (generate_logs.py), not the NPC voices.
LOGS = {
    "Clinic": ("Audio Log: Dr. Okafor", "okafor",
        "This is Dr. Amara Okafor, field clinic three. The fevers are the agent settling in, and they pass. Nobody "
        "here is sick anymore, not the way we thought. We're carrying it, every one of us. I've packed the case "
        "files. Get them to someone still doing research. Someone who wants a cure, not a weapon."),
    "Air": ("Audio Log: Station 14", "technician",
        "Station fourteen, nine days on. The readings never went back to zero. They rise and fall with the weather. "
        "Last night the sky went red over the ridge and the count tripled, and the dead were screaming at it. I "
        "think the cloud comes back. I think that's what the red nights are."),
    "Evac": ("Audio Log: Dr. Brandt", "brandt",
        "Brandt, evacuation point C. We left the original strain behind. Mara wouldn't let it leave the core. "
        "Without it, every batch we make is a copy of a copy. Whoever finishes this will have to go back to Calder "
        "Ridge, into the worst of the air. I'm sorry."),
    "Lab01": ("Audio Log: Dr. Quill, Day Six", "quill",
        "Mara Quill, day six. Something in the chamber is changing them. The air in here is the thickest anywhere, "
        "and the dead that breathe it come back wrong. Bigger. Faster. I can hear them in the vents. I've sealed the "
        "core."),
    "Lab02": ("Audio Log: Dr. Quill, Last", "quill",
        "If you're hearing this, you got past them. Freezer four. Take the original strain. Make the cure, and put it "
        "back into the air the way this went out. And whoever you work for, don't let them keep it."),
}
