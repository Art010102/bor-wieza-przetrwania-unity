using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// String table for the 7 languages of the web version. Polish is the
/// default. All menu / HUD / build names go through Localization.Get so
/// the whole UI can be switched at runtime from the settings panel.
/// Language choice persists in PlayerPrefs and in the save file.
/// </summary>
public enum GameLanguage { Polish = 0, English = 1, Spanish = 2, German = 3, French = 4, Chinese = 5, Hindi = 6 }

public static class Localization
{
    public static GameLanguage Current { get; private set; } = GameLanguage.Polish;
    public static event System.Action OnLanguageChanged;

    public static readonly string[] LanguageNames =
        { "Polski", "English", "Español", "Deutsch", "Français", "中文", "हिन्दी" };

    private const string PrefsKey = "bor_language";

    static Localization()
    {
        if (PlayerPrefs.HasKey(PrefsKey))
            Current = (GameLanguage)PlayerPrefs.GetInt(PrefsKey);
    }

    public static void SetLanguage(GameLanguage language)
    {
        Current = language;
        PlayerPrefs.SetInt(PrefsKey, (int)language);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke();
    }

    public static void SetLanguageByIndex(int index)
    {
        if (index < 0 || index > 6) return;
        SetLanguage((GameLanguage)index);
    }

    public static string Get(string key)
    {
        if (Table.TryGetValue(key, out string[] values))
        {
            int i = (int)Current;
            if (i >= 0 && i < values.Length && !string.IsNullOrEmpty(values[i])) return values[i];
            return values[0];
        }
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(Get(key), args);
    }

    public static string BuildingName(BuildingType type)
    {
        return Get("b_" + type.ToString().ToLowerInvariant());
    }

    // Order per row: PL, EN, ES, DE, FR, ZH, HI.
    private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
    {
        { "loading_models", new[] { "Ładowanie modeli...", "Loading models...", "Cargando modelos...", "Modelle werden geladen...", "Chargement des modèles...", "正在加载模型...", "मॉडल लोड हो रहे हैं..." } },
        { "loading_map", new[] { "Tworzenie wyspy...", "Growing the island...", "Creando la isla...", "Die Insel wächst...", "Création de l'île...", "正在生成岛屿...", "द्वीप बन रहा है..." } },
        { "loading_world", new[] { "Budzenie lasu...", "Waking the forest...", "Despertando el bosque...", "Der Wald erwacht...", "Réveil de la forêt...", "正在唤醒森林...", "जंगल जाग रहा है..." } },
        { "tip_1", new[] { "Wilki atakują falami co minutę. Zbuduj palisadę przed zmrokiem.", "Wolves attack in waves every minute. Build a palisade before dark.", "Los lobos atacan en oleadas cada minuto. Construye una empalizada antes del anochecer.", "Wölfe greifen jede Minute in Wellen an. Baue vor Einbruch der Dunkelheit eine Palisade.", "Les loups attaquent en vagues chaque minute. Construis une palissade avant la nuit.", "狼群每分钟成波进攻。天黑前建好栅栏。", "भेड़िए हर मिनट लहरों में हमला करते हैं। अंधेरे से पहले बाड़ बनाओ।" } },
        { "tip_2", new[] { "Jagody gaszą głód, pieczone mięso leczy i syci.", "Berries ease hunger, cooked meat heals and feeds.", "Las bayas calman el hambre, la carne cocida cura y alimenta.", "Beeren stillen den Hunger, gebratenes Fleisch heilt und sättigt.", "Les baies calment la faim, la viande cuite soigne et nourrit.", "浆果缓解饥饿，烤肉能治疗并填饱肚子。", "बेर भूख मिटाते हैं, पका मांस ठीक करता और पेट भरता है।" } },
        { "tip_3", new[] { "Katapulta na wieży sama ostrzeliwuje wilki w zasięgu.", "A catapult on a tower shoots wolves in range by itself.", "Una catapulta en la torre dispara sola a los lobos cercanos.", "Ein Katapult auf dem Turm beschießt Wölfe in Reichweite von selbst.", "Une catapulte sur la tour tire seule sur les loups à portée.", "塔上的投石机自动攻击范围内的狼。", "टावर पर लगा गुलेल अपने आप भेड़ियों पर हमला करता है।" } },
        { "tip_4", new[] { "Od poziomu 5 stół warsztatowy daje łódź i wędkę.", "From level 5 the workbench gives a boat and a fishing rod.", "Desde el nivel 5 la mesa de trabajo da un barco y una caña.", "Ab Stufe 5 gibt die Werkbank Boot und Angel.", "Dès le niveau 5, l'établi donne un bateau et une canne à pêche.", "5级后工作台可以制作船和鱼竿。", "स्तर 5 से कार्यशाला नाव और मछली पकड़ने की छड़ी देती है।" } },
        { "tip_5", new[] { "Sąsiednie wyspy kryją niedźwiedzie i lepsze łupy.", "Neighbour islands hide bears and better loot.", "Las islas vecinas esconden osos y mejor botín.", "Nachbarinseln verbergen Bären und bessere Beute.", "Les îles voisines cachent des ours et un meilleur butin.", "邻近岛屿藏着熊和更好的战利品。", "पड़ोसी द्वीपों पर भालू और बेहतर लूट है।" } },
        { "game_title", new[] { "Bór: Wieża Przetrwania", "Bór: Forest Tower Survival", "Bór: Supervivencia en el bosque", "Bór: Waldturm-Überleben", "Bór : Survie de la tour forestière", "博尔：森林塔生存", "बोर: वन टॉवर सर्वाइवल" } },
        { "menu_new", new[] { "Nowa gra", "New Game", "Juego nuevo", "Neues Spiel", "Nouvelle partie", "新游戏", "नया खेल" } },
        { "menu_continue", new[] { "Kontynuuj", "Continue", "Continuar", "Weiter", "Continuer", "继续", "जारी रखें" } },
        { "menu_settings", new[] { "Ustawienia", "Settings", "Ajustes", "Einstellungen", "Paramètres", "设置", "सेटिंग्स" } },
        { "menu_howto", new[] { "Jak grać", "How to play", "Cómo jugar", "Spielanleitung", "Comment jouer", "玩法", "कैसे खेलें" } },
        { "settings_title", new[] { "Ustawienia", "Settings", "Ajustes", "Einstellungen", "Paramètres", "设置", "सेटिंग्स" } },
        { "settings_language", new[] { "Język", "Language", "Idioma", "Sprache", "Langue", "语言", "भाषा" } },
        { "settings_camera", new[] { "Odległość kamery", "Camera distance", "Distancia de cámara", "Kameraabstand", "Distance de caméra", "镜头距离", "कैमरा दूरी" } },
        { "back", new[] { "Wstecz", "Back", "Atrás", "Zurück", "Retour", "返回", "वापस" } },
        { "close", new[] { "Zamknij", "Close", "Cerrar", "Schließen", "Fermer", "关闭", "बंद करें" } },
        { "pause_title", new[] { "Pauza", "Pause", "Pausa", "Pause", "Pause", "暂停", "विराम" } },
        { "resume", new[] { "Wznów", "Resume", "Continuar", "Fortsetzen", "Reprendre", "继续", "फिर शुरू करें" } },
        { "save_game", new[] { "Zapisz", "Save", "Guardar", "Speichern", "Enregistrer", "保存", "सहेजें" } },
        { "howto_title", new[] { "Jak grać", "How to play", "Cómo jugar", "Spielanleitung", "Comment jouer", "玩法", "कैसे खेलें" } },
        { "howto_body", new[] {
            "Przetrwaj na leśnej wyspie. Ścinaj drzewa toporem, zbieraj jagody i włókno z trawy. Buduj bazy z menu budowy: pierwsza budowla zaczyna oblężenie wilków, fale rosną co minutę. Gotuj mięso przy ognisku, jedz, żeby nie głodować. Zdobywaj XP, odblokowuj nowe budowle w Planie rozwoju, zbuduj łódź przy warsztacie i pływaj na sąsiednie wyspy. Łów ryby przy bojach.",
            "Survive on a forest island. Chop trees with the axe, gather berries and fiber from grass. Build from the build menu: the first building starts the wolf siege, waves grow every minute. Cook meat at a campfire and eat to avoid starving. Earn XP, unlock new buildings in the Development plan, craft a boat at the workbench and sail to the neighbour islands. Fish at the buoys.",
            "Sobrevive en una isla forestal. Corta árboles con el hacha, recoge bayas y fibra de la hierba. Construye desde el menú: el primer edificio inicia el asedio de lobos, las oleadas crecen cada minuto. Cocina carne en la hoguera y come para no morir de hambre. Gana XP, desbloquea edificios en el Plan de desarrollo, fabrica un barco en el banco de trabajo y navega a las islas vecinas. Pesca en las boyas.",
            "Überlebe auf einer Waldinsel. Fälle Bäume mit der Axt, sammle Beeren und Fasern aus Gras. Baue aus dem Baumenü: Das erste Gebäude startet die Wolfsbelagerung, die Wellen wachsen jede Minute. Koche Fleisch am Lagerfeuer und iss, um nicht zu verhungern. Sammle XP, schalte neue Gebäude im Entwicklungsplan frei, baue ein Boot an der Werkbank und segle zu den Nachbarinseln. Angle an den Bojen.",
            "Survivez sur une île forestière. Coupez des arbres à la hache, cueillez des baies et des fibres dans l'herbe. Construisez depuis le menu : le premier bâtiment déclenche le siège des loups, les vagues grandissent chaque minute. Cuisinez la viande au feu de camp et mangez pour ne pas mourir de faim. Gagnez de l'XP, débloquez de nouveaux bâtiments dans le Plan de développement, fabriquez un bateau à l'établi et naviguez vers les îles voisines. Pêchez aux bouées.",
            "在森林岛上生存。用斧头砍树，采集浆果和草纤维。从建造菜单建造：第一座建筑会引发狼群围攻，波次每分钟增强。在篝火旁烤肉并进食以免饿死。赚取经验值，在发展计划中解锁新建筑，在工作台制作小船，航行到邻近岛屿。在浮标处钓鱼。",
            "एक वन द्वीप पर जीवित रहें। कुल्हाड़ी से पेड़ काटें, जामुन और घास से रेशा इकट्ठा करें। निर्माण मेनू से बनाएँ: पहला भवन भेड़ियों की घेराबंदी शुरू करता है, लहरें हर मिनट बढ़ती हैं। अलाव पर मांस पकाएँ और भूख से बचने के लिए खाएँ। XP कमाएँ, विकास योजना में नए भवन खोलें, कार्यbench पर नाव बनाएँ और पड़ोसी द्वीपों की ओर जाएँ। बोयों पर मछली पकड़ें।" } },
        { "inventory_title", new[] { "Plecak", "Inventory", "Inventario", "Inventar", "Inventaire", "背包", "इन्वेंटरी" } },
        { "plan_title", new[] { "Plan rozwoju", "Development plan", "Plan de desarrollo", "Entwicklungsplan", "Plan de développement", "发展计划", "विकास योजना" } },
        { "level", new[] { "Poziom", "Level", "Nivel", "Stufe", "Niveau", "等级", "स्तर" } },
        { "xp", new[] { "XP", "XP", "XP", "XP", "XP", "经验", "XP" } },
        { "wood", new[] { "Drewno", "Wood", "Madera", "Holz", "Bois", "木材", "लकड़ी" } },
        { "berry", new[] { "Jagody", "Berries", "Bayas", "Beeren", "Baies", "浆果", "जामुन" } },
        { "fiber", new[] { "Włókno", "Fiber", "Fibra", "Faser", "Fibre", "纤维", "रेशा" } },
        { "meat_raw", new[] { "Surowe mięso", "Raw meat", "Carne cruda", "Rohes Fleisch", "Viande crue", "生肉", "कच्चा मांस" } },
        { "meat_cooked", new[] { "Pieczone mięso", "Cooked meat", "Carne cocida", "Gebratenes Fleisch", "Viande cuite", "熟肉", "पका मांस" } },
        { "fish_raw", new[] { "Surowa ryba", "Raw fish", "Pescado crudo", "Roher Fisch", "Poisson cru", "生鱼", "कच्ची मछली" } },
        { "fish_cooked", new[] { "Pieczona ryba", "Cooked fish", "Pescado cocido", "Gebratener Fisch", "Poisson cuit", "熟鱼", "पकी मछली" } },
        { "siege_wolves", new[] { "Wilki oblężnicze: {0}", "Siege wolves: {0}", "Lobos de asedio: {0}", "Belagerungswölfe: {0}", "Loups de siège : {0}", "围攻狼群：{0}", "घेराबंदी भेड़िये: {0}" } },
        { "build", new[] { "Budowa", "Build", "Construir", "Bauen", "Construire", "建造", "निर्माण" } },
        { "axe", new[] { "Topór", "Axe", "Hacha", "Axt", "Hache", "斧头", "कुल्हाड़ी" } },
        { "use", new[] { "Użyj", "Use", "Usar", "Benutzen", "Utiliser", "使用", "उपयोग" } },
        { "fish_action", new[] { "Łów", "Fish", "Pescar", "Angeln", "Pêcher", "钓鱼", "मछली पकड़ें" } },
        { "craft", new[] { "Wytwórz", "Craft", "Fabricar", "Herstellen", "Fabriquer", "制作", "बनाएँ" } },
        { "craft_boat", new[] { "Łódź", "Boat", "Barco", "Boot", "Bateau", "小船", "नाव" } },
        { "craft_rod", new[] { "Wędka", "Fishing rod", "Caña de pescar", "Angelrute", "Canne à pêche", "钓竿", "मछली का कांटा" } },
        { "craft_golden_rod", new[] { "Złota wędka", "Golden rod", "Caña dorada", "Goldene Angel", "Canne dorée", "金钓竿", "सुनहरा कांटा" } },
        { "owned", new[] { "Masz", "Owned", "Tuyo", "Vorhanden", "Possédé", "已拥有", "उपलब्ध" } },
        { "locked_level", new[] { "Poziom {0}", "Level {0}", "Nivel {0}", "Stufe {0}", "Niveau {0}", "等级 {0}", "स्तर {0}" } },
        { "cost", new[] { "{0} drewna, {1} włókna", "{0} wood, {1} fiber", "{0} madera, {1} fibra", "{0} Holz, {1} Faser", "{0} bois, {1} fibre", "{0} 木材，{1} 纤维", "{0} लकड़ी, {1} रेशा" } },
        { "boat_need_workbench", new[] { "Zbuduj warsztat i stań przy nim", "Build a workbench and stand near it", "Construye un banco de trabajo y acércate", "Baue eine Werkbank und stelle dich daneben", "Construisez un établi et approchez-vous", "建造工作台并站在旁边", "कार्यbench बनाएँ और पास खड़े हों" } },
        { "fish_bite", new[] { "Brania! Kliknij Łów!", "Bite! Press Fish!", "¡Picó! ¡Pulsa Pescar!", "Biss! Drücke Angeln!", "Touche ! Appuyez sur Pêcher !", "上钩了！点钓鱼！", "काटा! मछली दबाएँ!" } },
        { "b_floor", new[] { "Podłoga", "Floor", "Suelo", "Boden", "Sol", "地板", "फर्श" } },
        { "b_wall", new[] { "Ściana", "Wall", "Pared", "Wand", "Mur", "墙", "दीवार" } },
        { "b_door", new[] { "Drzwi", "Door", "Puerta", "Tür", "Porte", "门", "दरवाज़ा" } },
        { "b_bed", new[] { "Łóżko", "Bed", "Cama", "Bett", "Lit", "床", "बिस्तर" } },
        { "b_campfire", new[] { "Ognisko", "Campfire", "Hoguera", "Lagerfeuer", "Feu de camp", "篝火", "अलाव" } },
        { "b_fence", new[] { "Płot", "Fence", "Valla", "Zaun", "Clôture", "栅栏", "बाड़" } },
        { "b_workbench", new[] { "Warsztat", "Workbench", "Banco de trabajo", "Werkbank", "Établi", "工作台", "कार्यbench" } },
        { "b_catapult", new[] { "Katapulta", "Catapult", "Catapulta", "Katapult", "Catapulte", "投石机", "गुलेल यंत्र" } },
        { "b_watchtower", new[] { "Wieża strażnicza", "Watchtower", "Torre de vigilancia", "Wachturm", "Tour de guet", "瞭望塔", "पहरा मीनार" } },
        { "b_spikes", new[] { "Kolce", "Spikes", "Púas", "Stacheln", "Pics", "尖刺", "कांटे" } },
        { "b_torch", new[] { "Pochodnia", "Torch", "Antorcha", "Fackel", "Torche", "火把", "मशाल" } },
        { "b_pier", new[] { "Pomost", "Pier", "Muelle", "Steg", "Ponton", "码头", "घाट" } },
        { "b_stonewall", new[] { "Kamienna ściana", "Stone wall", "Muro de piedra", "Steinmauer", "Mur de pierre", "石墙", "पत्थर की दीवार" } },
        { "b_ballista", new[] { "Balista", "Ballista", "Balista", "Balliste", "Baliste", "弩炮", "बैलिस्टा" } },
        { "b_smokehouse", new[] { "Wędzarnia", "Smokehouse", "Ahumadero", "Räucherei", "Fumoir", "熏房", "धुआंघर" } },
        { "b_lighthouse", new[] { "Latarnia", "Lighthouse", "Faro", "Leuchtturm", "Phare", "灯塔", "प्रकाश स्तंभ" } },
        { "b_keep", new[] { "Twierdza", "Keep", "Torreón", "Bergfried", "Donjon", "主堡", "गढ़" } },
        { "b_harbor", new[] { "Przystań", "Harbor", "Puerto", "Hafen", "Port", "港口", "बंदरगाह" } },
    };
}
