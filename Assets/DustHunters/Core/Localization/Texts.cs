using System;
using System.Collections.Generic;
using System.Globalization;

namespace DustHunters.Core.Localization
{
    public static class Texts
    {
        public const string French = "fr";
        public const string English = "en";

        static readonly Dictionary<string, (string Fr, string En)> Table = new Dictionary<string, (string, string)>
        {
            ["app.title"] = ("DUST HUNTERS", "DUST HUNTERS"),
            ["app.tagline"] = ("Votre aspirateur devient un chasseur de créatures.", "Your vacuum cleaner becomes a creature hunter."),

            ["common.back"] = ("Retour", "Back"),
            ["common.cancel"] = ("Annuler", "Cancel"),
            ["common.continue"] = ("Continuer", "Continue"),
            ["common.confirm"] = ("Confirmer", "Confirm"),
            ["common.retry"] = ("Réessayer", "Try again"),
            ["common.undo"] = ("Annuler le dernier point", "Undo last point"),
            ["common.finish"] = ("Terminer", "Finish"),
            ["common.yes"] = ("Oui", "On"),
            ["common.no"] = ("Non", "Off"),
            ["common.wait"] = ("Un instant…", "One moment…"),

            ["welcome.title"] = ("BIENVENUE", "WELCOME"),
            ["welcome.body"] = (
                "Le jeu suit la tête de votre aspirateur et note le sol qu'elle a parcouru.\n\nIl mesure une surface couverte, pas la propreté réelle du sol.\n\nLes images des caméras restent dans le casque et ne sont jamais enregistrées.",
                "The game follows your vacuum head and records the floor it has passed over.\n\nIt measures covered area, not how clean the floor really is.\n\nCamera images stay on the headset and are never recorded."),
            ["safety.title"] = ("AVANT DE JOUER", "BEFORE YOU PLAY"),
            ["safety.body"] = (
                "• Gardez le pas : aller vite ne rapporte rien.\n• Surveillez le câble, les meubles, les enfants et les animaux.\n• N'aspirez jamais dans un escalier avec le casque.\n• Rangez les objets fragiles et les liquides.\n• Retirez le casque en cas de gêne ou de vertige.",
                "• Walk at your usual pace: speed earns nothing.\n• Watch out for the cord, furniture, children and pets.\n• Never vacuum on stairs while wearing the headset.\n• Put away fragile objects and liquids.\n• Take the headset off if you feel unwell or dizzy."),
            ["safety.accept"] = ("J'ai compris", "I understand"),
            ["permissions.title"] = ("AUTORISATIONS", "PERMISSIONS"),
            ["permissions.body"] = (
                "Pièce : pour connaître le sol, les murs et les meubles.\n\nCaméras : pour suivre la tête de l'aspirateur sans rien ajouter dessus.\n\nVous pouvez refuser. Le jeu proposera alors le tracé manuel et la manette.",
                "Room: to know the floor, walls and furniture.\n\nCameras: to follow the vacuum head without attaching anything to it.\n\nYou can refuse. The game will then offer manual outlining and the controller."),
            ["permissions.ask"] = ("Demander les autorisations", "Ask for permissions"),

            ["home.play"] = ("Nettoyer", "Clean"),
            ["home.zen"] = ("Mode zen", "Zen mode"),
            ["home.room"] = ("Pièce", "Room"),
            ["home.vacuum"] = ("Aspirateur", "Vacuum"),
            ["home.bestiary"] = ("Bestiaire", "Bestiary"),
            ["home.progress"] = ("Progression", "Progress"),
            ["home.settings"] = ("Réglages", "Settings"),
            ["home.ready"] = ("{0} · {1} m² à nettoyer", "{0} · {1} m² to clean"),
            ["home.need_room"] = ("Commencez par préparer la pièce.", "Start by preparing the room."),
            ["home.need_vacuum"] = ("La pièce est prête. Calibrez maintenant l'aspirateur.", "The room is ready. Now calibrate the vacuum."),
            ["home.level"] = ("Niveau {0} · {1} / {2} XP", "Level {0} · {1} / {2} XP"),
            ["home.not_localized"] = ("Regardez autour de vous pour que le casque reconnaisse la pièce.", "Look around so the headset can recognise the room."),

            ["room.title"] = ("PIÈCE", "ROOM"),
            ["room.body"] = (
                "Utilisez la pièce déjà numérisée par le casque, ou tracez vous-même la zone à nettoyer au sol.",
                "Use the room your headset has already scanned, or outline the area to clean on the floor yourself."),
            ["room.scan"] = ("Utiliser la pièce du casque", "Use the headset's room"),
            ["room.rescan"] = ("Numériser à nouveau", "Scan again"),
            ["room.manual"] = ("Tracer la zone au sol", "Outline the area"),
            ["room.saved"] = ("Pièces enregistrées", "Saved rooms"),
            ["room.default_name"] = ("Pièce {0}", "Room {0}"),
            ["room.scanning"] = ("Lecture de la pièce…", "Reading the room…"),
            ["room.error.PermissionDenied"] = ("L'accès à la pièce est refusé. Tracez la zone au sol, ou autorisez l'accès dans les réglages du casque.", "Room access is denied. Outline the area on the floor, or allow access in the headset settings."),
            ["room.error.NoRoom"] = ("Le casque ne connaît pas encore cette pièce. Lancez une numérisation ou tracez la zone.", "The headset does not know this room yet. Start a scan or outline the area."),
            ["room.error.Unsupported"] = ("La numérisation n'est pas disponible ici. Tracez la zone au sol.", "Scanning is not available here. Outline the area on the floor."),
            ["room.error.Failed"] = ("La pièce n'a pas pu être lue. Réessayez en regardant autour de vous.", "The room could not be read. Look around and try again."),
            ["room.outline"] = ("Pointez chaque coin de la zone au sol et appuyez sur la gâchette. {0} point(s).", "Point at each corner of the area on the floor and pull the trigger. {0} point(s)."),
            ["room.floor"] = ("Touchez le sol avec la manette ou le bout du doigt, puis appuyez sur la gâchette ou pincez.", "Touch the floor with the controller or your fingertip, then pull the trigger or pinch."),
            ["room.review"] = ("{0} m² accessibles. Ajoutez les zones à éviter. Un escalier doit toujours être signalé : le jeu garde 40 cm de marge et se met en pause à l'approche.", "{0} m² accessible. Add the areas to avoid. Always mark stairs: the game keeps a 40 cm margin and pauses when you get close."),
            ["room.add_excluded"] = ("Zone à éviter", "Area to avoid"),
            ["room.add_stairs"] = ("Escalier", "Stairs"),
            ["room.add_rug"] = ("Tapis", "Rug"),
            ["room.remove_zone"] = ("Retirer la dernière zone", "Remove last area"),
            ["room.zone"] = ("Pointez les coins de la zone, puis terminez. {0} point(s).", "Point at the corners of the area, then finish. {0} point(s)."),
            ["room.invalid"] = ("La zone est trop petite ou incomplète.", "The area is too small or incomplete."),
            ["room.validate"] = ("Valider la pièce", "Save the room"),
            ["room.delete"] = ("Supprimer cette pièce", "Delete this room"),
            ["room.reset"] = ("Effacer la carte de nettoyage", "Clear the cleaning map"),

            ["vacuum.title"] = ("ASPIRATEUR", "VACUUM"),
            ["vacuum.body"] = (
                "Choisissez comment le jeu suit la tête de l'aspirateur.",
                "Choose how the game follows the vacuum head."),
            ["vacuum.current"] = ("Méthode : {0} · tête de {1} × {2} cm", "Method: {0} · head {1} × {2} cm"),
            ["vacuum.markerless"] = ("Sans marqueur (conseillé)", "No marker (recommended)"),
            ["vacuum.marker"] = ("Avec marqueur imprimé", "Printed marker"),
            ["vacuum.controller"] = ("Avec une manette fixée", "Attached controller"),
            ["vacuum.camera_missing"] = ("L'accès aux caméras est refusé : seule la manette est disponible.", "Camera access is denied: only the controller is available."),
            ["vacuum.method.Markerless"] = ("sans marqueur", "no marker"),
            ["vacuum.method.Marker"] = ("marqueur", "marker"),
            ["vacuum.method.Controller"] = ("manette", "controller"),
            ["vacuum.method.Simulated"] = ("simulée", "simulated"),
            ["vacuum.corner0"] = ("Posez la tête à plat. Montrez le coin AVANT GAUCHE.", "Lay the head flat. Point at the FRONT LEFT corner."),
            ["vacuum.corner1"] = ("Montrez le coin AVANT DROIT.", "Point at the FRONT RIGHT corner."),
            ["vacuum.corner2"] = ("Montrez le coin ARRIÈRE DROIT.", "Point at the BACK RIGHT corner."),
            ["vacuum.corner_help"] = ("Approchez la manette ou le doigt du coin, au ras du sol, puis validez avec la gâchette ou un pincement.", "Bring the controller or your finger to the corner, close to the floor, then pull the trigger or pinch."),
            ["vacuum.which_controller"] = ("Fixez solidement une manette sur la tête, puis bougez-la : elle sera reconnue. Validez avec l'autre main.", "Fix one controller firmly to the head, then move it so it is recognised. Confirm with your other hand."),
            ["vacuum.adjust"] = ("Ajustez le contour jusqu'à ce qu'il entoure la tête.", "Adjust the outline until it surrounds the head."),
            ["vacuum.adjust.width"] = ("Largeur {0} cm", "Width {0} cm"),
            ["vacuum.adjust.length"] = ("Longueur {0} cm", "Length {0} cm"),
            ["vacuum.adjust.yaw"] = ("Rotation", "Rotation"),
            ["vacuum.adjust.forward"] = ("Avant / arrière", "Forward / back"),
            ["vacuum.adjust.side"] = ("Gauche / droite", "Left / right"),
            ["vacuum.adjust.height"] = ("Hauteur de la tête {0} cm", "Head height {0} cm"),
            ["vacuum.hold"] = ("Ne touchez plus la tête et regardez-la. {0} %", "Let go of the head and look at it. {0}%"),
            ["vacuum.hold_marker"] = ("Collez le marqueur à plat sur la tête, visible d'en haut, et regardez-le. {0} %", "Stick the marker flat on the head, visible from above, and look at it. {0}%"),
            ["vacuum.good"] = ("Calibration réussie. Écart mesuré : {0} mm.", "Calibration successful. Measured deviation: {0} mm."),
            ["vacuum.good_markerless"] = ("Calibration réussie. Lisibilité de la tête : {0} %.", "Calibration successful. Head visibility: {0}%."),
            ["vacuum.poor_markerless"] = (
                "La tête se distingue mal du sol ({0} %). Le suivi risque de décrocher : le marqueur imprimé sera plus fiable.",
                "The head is hard to tell from the floor ({0}%). Tracking may drop out: the printed marker will be more reliable."),
            ["vacuum.use_anyway"] = ("Garder quand même", "Keep it anyway"),
            ["vacuum.test"] = ("Vérifier le suivi", "Check tracking"),
            ["vacuum.error.CornersNotRectangular"] = ("Les trois coins ne forment pas un rectangle. Recommencez.", "The three corners do not form a rectangle. Start again."),
            ["vacuum.error.ImplausibleSize"] = ("Ces dimensions ne correspondent pas à une tête d'aspirateur. Recommencez.", "These dimensions do not match a vacuum head. Start again."),
            ["vacuum.error.NotEnoughSamples"] = ("Le suivi n'a pas assez vu la tête. Vérifiez la lumière et recommencez.", "Tracking did not see the head enough. Check the lighting and start again."),
            ["vacuum.error.TrackerMoving"] = ("La tête a bougé pendant la mesure. Recommencez sans la toucher.", "The head moved during the measurement. Start again without touching it."),

            ["align.title"] = ("PLACEZ LA TÊTE", "PLACE THE HEAD"),
            ["align.body"] = ("Posez la tête dans le contour lumineux, flèche vers l'avant, puis validez.", "Put the head inside the glowing outline, arrow pointing forward, then confirm."),
            ["align.ready"] = ("La tête y est", "Head in place"),
            ["align.searching"] = ("Recherche de la tête… Regardez-la.", "Looking for the head… Look at it."),

            ["hud.coverage"] = ("Sol couvert", "Floor covered"),
            ["hud.spots"] = ("Contaminations", "Contaminations"),
            ["hud.creatures"] = ("Créatures", "Creatures"),
            ["hud.goal"] = ("Objectif {0} %", "Goal {0}%"),
            ["hud.pause"] = ("Pause", "Pause"),
            ["hud.inspect"] = ("Zones oubliées", "Missed areas"),
            ["hud.finish"] = ("Terminer", "Finish"),
            ["hud.complete"] = ("Objectif atteint ! Vous pouvez continuer ou terminer.", "Goal reached! You can carry on or finish."),
            ["status.Tracking"] = ("Suivi actif", "Tracking"),
            ["status.Unreliable"] = ("Suivi incertain", "Uncertain tracking"),
            ["status.Lifted"] = ("Tête soulevée", "Head lifted"),
            ["status.Lost"] = ("Tête perdue : regardez-la", "Head lost: look at it"),
            ["warning.TooFast"] = ("Ralentissez : aller vite ne rapporte rien.", "Slow down: speed earns nothing."),
            ["warning.HazardAhead"] = ("Attention, escalier proche !", "Careful, stairs nearby!"),

            ["pause.title"] = ("PAUSE", "PAUSED"),
            ["pause.Player"] = ("Prenez votre temps. La progression est conservée.", "Take your time. Your progress is kept."),
            ["pause.HeadsetRemoved"] = ("Le casque a été retiré. La progression est conservée.", "The headset was removed. Your progress is kept."),
            ["pause.FocusLost"] = ("Le menu du casque a pris la main. La progression est conservée.", "The headset menu took over. Your progress is kept."),
            ["pause.SpatialTrackingLost"] = ("Le casque ne se repère plus. Regardez autour de vous et allumez la lumière.", "The headset has lost its position. Look around and turn on the light."),
            ["pause.NearHazard"] = ("Vous êtes trop près de l'escalier. Reculez avant de reprendre.", "You are too close to the stairs. Step back before resuming."),
            ["pause.LeftRoom"] = ("Vous avez quitté la zone. Revenez avant de reprendre.", "You have left the area. Come back before resuming."),
            ["pause.resume"] = ("Reprendre", "Resume"),

            ["results.complete"] = ("MISSION TERMINÉE", "MISSION COMPLETE"),
            ["results.partial"] = ("SÉANCE TERMINÉE", "SESSION COMPLETE"),
            ["results.body"] = (
                "Sol couvert : {0} %  ·  {1} m²\nContaminations retirées : {2} / {3}\nCréatures capturées : {4}\nDurée : {5}\nGeste maîtrisé : {6} %",
                "Floor covered: {0}%  ·  {1} m²\nContaminations removed: {2} / {3}\nCreatures captured: {4}\nTime: {5}\nSteady handling: {6}%"),
            ["results.xp"] = ("+{0} XP", "+{0} XP"),
            ["results.level"] = ("Niveau {0} atteint !", "Level {0} reached!"),
            ["results.species"] = ("Nouvelle espèce : {0}", "New species: {0}"),
            ["results.note"] = ("Surface parcourue par la tête, et non propreté mesurée.", "Area passed over by the head, not measured cleanliness."),
            ["results.home"] = ("Accueil", "Home"),

            ["bestiary.title"] = ("BESTIAIRE", "BESTIARY"),
            ["bestiary.unknown"] = ("Espèce inconnue", "Unknown species"),
            ["bestiary.count"] = ("{0} capture(s) · {1} / {2} variantes", "{0} captured · {1} / {2} variants"),
            ["species.dustling"] = ("Mouton curieux", "Dustling"),
            ["species.dustling.info"] = ("Roule doucement en boule et adore les tapis. Sursaute au bruit de l'aspirateur.", "Rolls gently along and loves rugs. Startles at the sound of the vacuum."),
            ["species.sporewalker"] = ("Marche-spores", "Sporewalker"),
            ["species.sporewalker.info"] = ("Avance à petits pas en semant des lueurs ambrées. Inoffensif et très lent.", "Walks in tiny steps, leaving amber glows behind. Harmless and very slow."),
            ["species.glimmer"] = ("Scintille", "Glimmer"),
            ["species.glimmer.info"] = ("Rare et timide. N'apparaît qu'une fois la moitié du sol couverte.", "Rare and shy. Only appears once half the floor is covered."),
            ["rarity.Common"] = ("Commune", "Common"),
            ["rarity.Uncommon"] = ("Peu commune", "Uncommon"),
            ["rarity.Rare"] = ("Rare", "Rare"),

            ["progress.title"] = ("PROGRESSION", "PROGRESS"),
            ["progress.body"] = (
                "Niveau {0}  ·  {1} XP\nMissions réussies : {2}\nSol couvert au total : {3} m²\nTemps de jeu : {4}",
                "Level {0}  ·  {1} XP\nMissions completed: {2}\nTotal floor covered: {3} m²\nPlay time: {4}"),
            ["progress.achievements"] = ("Succès", "Achievements"),
            ["achievement.first_mission"] = ("Première mission", "First mission"),
            ["achievement.ten_missions"] = ("Dix missions", "Ten missions"),
            ["achievement.hundred_square_meters"] = ("Cent mètres carrés", "One hundred square metres"),
            ["achievement.meticulous"] = ("97 % du sol en une séance", "97% of the floor in one session"),
            ["achievement.full_bestiary"] = ("Trois espèces capturées", "All three species captured"),

            ["settings.title"] = ("RÉGLAGES", "SETTINGS"),
            ["settings.language"] = ("Langue : français", "Language: English"),
            ["settings.effects"] = ("Effets sonores", "Sound effects"),
            ["settings.music"] = ("Ambiance", "Ambience"),
            ["settings.reduced"] = ("Effets réduits : {0}", "Reduced effects: {0}"),
            ["settings.diagnostics"] = ("Diagnostic du suivi : {0}", "Tracking diagnostics: {0}"),
            ["settings.delete"] = ("Effacer toutes mes données", "Erase all my data"),
            ["settings.delete_title"] = ("TOUT EFFACER ?", "ERASE EVERYTHING?"),
            ["settings.delete_body"] = (
                "Les pièces, la calibration, la progression et les réglages seront supprimés du casque. Cette action est définitive.",
                "Rooms, calibration, progress and settings will be removed from the headset. This cannot be undone."),
            ["settings.delete_confirm"] = ("Tout effacer", "Erase everything"),
            ["settings.credits"] = ("Dust Hunters {0} · tout reste sur ce casque", "Dust Hunters {0} · everything stays on this headset"),

            ["diagnostics.title"] = ("DIAGNOSTIC DU SUIVI", "TRACKING DIAGNOSTICS"),
            ["diagnostics.body"] = (
                "État : {0}\nConfiance : {1} %   Vitesse : {2} m/s\nHauteur : {3} mm   Inclinaison : {4}°\nMesures : {5} /s   Valides : {6} %\nTremblement : {7} mm   Latence : {8} ms\nCalcul : {9} ms   Pertes : {10}\nDistance mesurée : {11} cm",
                "State: {0}\nConfidence: {1}%   Speed: {2} m/s\nHeight: {3} mm   Tilt: {4}°\nSamples: {5} /s   Valid: {6}%\nJitter: {7} mm   Latency: {8} ms\nProcessing: {9} ms   Losses: {10}\nMeasured distance: {11} cm"),
            ["diagnostics.measure"] = ("Mesurer depuis ici", "Measure from here"),
            ["diagnostics.export"] = ("Exporter le journal", "Export the log"),
            ["diagnostics.exported"] = ("Journal enregistré : {0}", "Log saved: {0}")
        };

        static string _language = French;

        public static string Language
        {
            get => _language;
            set => _language = value == English ? English : French;
        }

        public static IEnumerable<string> Keys => Table.Keys;

        public static string Get(string key)
        {
            if (!Table.TryGetValue(key, out var entry)) return key;
            return _language == English ? entry.En : entry.Fr;
        }

        public static string Get(string key, params object[] values) => string.Format(Culture, Get(key), values);

        public static (string Fr, string En) Both(string key) => Table[key];

        public static CultureInfo Culture => _language == English ? CultureInfo.InvariantCulture : FrenchCulture;

        static readonly CultureInfo FrenchCulture = CreateFrench();

        static CultureInfo CreateFrench()
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = ",";
            return culture;
        }

        public static string Duration(double seconds)
        {
            var total = (int)Math.Max(0.0, seconds);
            return total >= 3600
                ? $"{total / 3600} h {total % 3600 / 60:00}"
                : $"{total / 60} min {total % 60:00} s";
        }
    }
}
