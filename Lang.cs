using UnityEngine.Localization.Settings;

namespace Drones;

// Every word the mod shows, in the player's own game language (English when the game's language is not here).
static class Lang
{
    public const int DroneTitle = 0, DroneDesc = 1, CtrlTitle = 2, CtrlDesc = 3, Launch = 4, Fly = 5, Mode = 6, Back = 7,
        Move = 8, UpDown = 9, Boost = 10, Drop = 11, Detonate = 12, Repair = 13, Salvage = 14, PickUp = 15, Attach = 16,
        Battery = 17, Hover = 18, Follow = 19, Orbit = 20, Bird = 21, Return = 22, Broken = 23, Manual = 24, Landed = 25,
        NoDrone = 26, SignalLost = 27, Damaged = 28, Look = 29, LowBattery = 30;

    static readonly Dictionary<string, string[]> Packs = new()
    {
        ["en"] = new[]
        {
            "Drone", "A small quadcopter with a camera under its nose. Launch it with the drone controller in your hands.",
            "Drone Controller", "Flies your drone. Its little screen shows the drone's link, height, distance and battery.",
            "Launch drone", "Fly", "Change mode", "Back to body", "Move", "Up / down", "Boost", "Drop payload", "Hold: detonate",
            "Repair", "Salvage parts", "Pick up drone", "Attach", "Replace battery",
            "Hover", "Follow me", "Orbit", "Bird's eye", "Return", "Broken", "Manual", "Landed",
            "No drone", "SIGNAL LOST", "DAMAGED", "Turn / camera", "LOW BATTERY",
        },
        ["es"] = new[]
        {
            "Dron", "Un pequeño cuadricóptero con una cámara en el morro. Lánzalo con el control del dron en las manos.",
            "Control del dron", "Pilota tu dron. Su pequeña pantalla muestra la señal, la altura, la distancia y la batería del dron.",
            "Lanzar dron", "Volar", "Cambiar modo", "Volver al cuerpo", "Mover", "Subir / bajar", "Turbo", "Soltar carga", "Mantener: detonar",
            "Reparar", "Desmontar piezas", "Recoger dron", "Enganchar", "Cambiar batería",
            "Flotar", "Seguirme", "Orbitar", "Vista de pájaro", "Volver", "Roto", "Manual", "Aterrizado",
            "Sin dron", "SIN SEÑAL", "DAÑADO", "Girar / cámara", "BATERÍA BAJA",
        },
        ["de"] = new[]
        {
            "Drohne", "Ein kleiner Quadrocopter mit einer Kamera an der Nase. Starte sie mit der Drohnensteuerung in den Händen.",
            "Drohnensteuerung", "Steuert deine Drohne. Ihr kleiner Bildschirm zeigt Signal, Höhe, Entfernung und Akku der Drohne.",
            "Drohne starten", "Fliegen", "Modus wechseln", "Zurück zum Körper", "Bewegen", "Hoch / runter", "Boost", "Last abwerfen", "Halten: zünden",
            "Reparieren", "Teile ausbauen", "Drohne aufheben", "Anbringen", "Akku tauschen",
            "Schweben", "Folgen", "Kreisen", "Vogelperspektive", "Zurückkehren", "Kaputt", "Manuell", "Gelandet",
            "Keine Drohne", "KEIN SIGNAL", "BESCHÄDIGT", "Drehen / Kamera", "AKKU SCHWACH",
        },
        ["fr"] = new[]
        {
            "Drone", "Un petit quadricoptère avec une caméra sous le nez. Lance-le avec la télécommande du drone en main.",
            "Télécommande du drone", "Pilote ton drone. Son petit écran affiche le signal, l'altitude, la distance et la batterie du drone.",
            "Lancer le drone", "Piloter", "Changer de mode", "Revenir au corps", "Se déplacer", "Monter / descendre", "Turbo", "Larguer la charge", "Maintenir : faire exploser",
            "Réparer", "Récupérer les pièces", "Ramasser le drone", "Attacher", "Changer la batterie",
            "Stationnaire", "Me suivre", "Orbite", "Vue d'oiseau", "Retour", "Cassé", "Manuel", "Posé",
            "Pas de drone", "SIGNAL PERDU", "ENDOMMAGÉ", "Tourner / caméra", "BATTERIE FAIBLE",
        },
        ["it"] = new[]
        {
            "Drone", "Un piccolo quadricottero con una telecamera sul muso. Lancialo con il radiocomando del drone in mano.",
            "Radiocomando del drone", "Pilota il tuo drone. Il suo piccolo schermo mostra segnale, altezza, distanza e batteria del drone.",
            "Lancia il drone", "Pilota", "Cambia modalità", "Torna al corpo", "Muovi", "Su / giù", "Turbo", "Sgancia il carico", "Tieni premuto: fai esplodere",
            "Ripara", "Recupera i pezzi", "Raccogli il drone", "Aggancia", "Cambia batteria",
            "Stazionario", "Seguimi", "Orbita", "Vista dall'alto", "Ritorno", "Rotto", "Manuale", "Atterrato",
            "Nessun drone", "SEGNALE PERSO", "DANNEGGIATO", "Ruota / telecamera", "BATTERIA SCARICA",
        },
        ["pt"] = new[]
        {
            "Drone", "Um pequeno quadricóptero com uma câmera no nariz. Lance-o com o controle do drone nas mãos.",
            "Controle do drone", "Pilota o seu drone. A pequena tela mostra o sinal, a altura, a distância e a bateria do drone.",
            "Lançar drone", "Pilotar", "Mudar modo", "Voltar ao corpo", "Mover", "Subir / descer", "Turbo", "Soltar carga", "Segurar: detonar",
            "Consertar", "Desmontar peças", "Pegar o drone", "Prender", "Trocar bateria",
            "Pairar", "Seguir-me", "Orbitar", "Visão aérea", "Voltar", "Quebrado", "Manual", "Pousado",
            "Sem drone", "SEM SINAL", "DANIFICADO", "Girar / câmera", "BATERIA FRACA",
        },
        ["ru"] = new[]
        {
            "Дрон", "Маленький квадрокоптер с камерой в носу. Запусти его, держа пульт дрона в руках.",
            "Пульт дрона", "Управляет дроном. На маленьком экране — связь, высота, расстояние и заряд дрона.",
            "Запустить дрон", "Лететь", "Сменить режим", "Вернуться в тело", "Движение", "Вверх / вниз", "Ускорение", "Сбросить груз", "Удерживать: взорвать",
            "Починить", "Разобрать на детали", "Подобрать дрон", "Прикрепить", "Заменить батарею",
            "Зависание", "За мной", "Облёт", "Вид сверху", "Возврат", "Сломан", "Ручной", "На земле",
            "Нет дрона", "НЕТ СИГНАЛА", "ПОВРЕЖДЁН", "Поворот / камера", "БАТАРЕЯ РАЗРЯЖЕНА",
        },
        ["pl"] = new[]
        {
            "Dron", "Mały kwadrokopter z kamerą w nosie. Wypuść go, trzymając kontroler drona w rękach.",
            "Kontroler drona", "Steruje dronem. Mały ekran pokazuje sygnał, wysokość, odległość i baterię drona.",
            "Wypuść drona", "Leć", "Zmień tryb", "Wróć do ciała", "Ruch", "W górę / w dół", "Przyspieszenie", "Zrzuć ładunek", "Przytrzymaj: zdetonuj",
            "Napraw", "Rozbierz na części", "Podnieś drona", "Przymocuj", "Wymień baterię",
            "Zawis", "Za mną", "Krążenie", "Z lotu ptaka", "Powrót", "Zepsuty", "Ręczny", "Wylądował",
            "Brak drona", "BRAK SYGNAŁU", "USZKODZONY", "Obrót / kamera", "SŁABA BATERIA",
        },
        ["ja"] = new[]
        {
            "ドローン", "機首にカメラを積んだ小さなクアッドコプター。ドローンのコントローラーを手に持って飛ばす。",
            "ドローンのコントローラー", "ドローンを操縦する。小さな画面に電波、高度、距離、バッテリーが表示される。",
            "ドローンを飛ばす", "操縦する", "モード切替", "体に戻る", "移動", "上昇 / 下降", "ブースト", "荷物を落とす", "長押し: 起爆",
            "修理する", "部品を回収", "ドローンを拾う", "取り付ける", "バッテリー交換",
            "ホバー", "追従", "旋回", "俯瞰", "帰還", "故障", "手動", "着陸",
            "ドローンなし", "信号なし", "損傷", "旋回 / カメラ", "バッテリー低下",
        },
        ["ko"] = new[]
        {
            "드론", "기수에 카메라가 달린 작은 쿼드콥터. 드론 조종기를 손에 들고 날린다.",
            "드론 조종기", "드론을 조종한다. 작은 화면에 신호, 고도, 거리, 배터리가 표시된다.",
            "드론 띄우기", "조종하기", "모드 변경", "몸으로 돌아가기", "이동", "상승 / 하강", "부스트", "짐 떨어뜨리기", "길게 누르기: 폭파",
            "수리하기", "부품 회수", "드론 줍기", "달기", "배터리 교체",
            "호버", "따라오기", "선회", "조감", "복귀", "고장", "수동", "착륙",
            "드론 없음", "신호 끊김", "손상됨", "회전 / 카메라", "배터리 부족",
        },
        ["zh"] = new[]
        {
            "无人机", "机头装有摄像头的小型四旋翼。手持无人机遥控器即可起飞。",
            "无人机遥控器", "操控你的无人机。小屏幕显示无人机的信号、高度、距离和电量。",
            "放飞无人机", "操控", "切换模式", "回到身体", "移动", "上升 / 下降", "加速", "投下挂载", "按住：引爆",
            "修理", "拆取零件", "捡起无人机", "挂上", "更换电池",
            "悬停", "跟随", "环绕", "鸟瞰", "返航", "已损坏", "手动", "已降落",
            "没有无人机", "信号丢失", "受损", "转向 / 镜头", "电量低",
        },
        ["zh-Hant"] = new[]
        {
            "無人機", "機頭裝有攝影機的小型四旋翼。手持無人機遙控器即可起飛。",
            "無人機遙控器", "操控你的無人機。小螢幕顯示無人機的訊號、高度、距離和電量。",
            "放飛無人機", "操控", "切換模式", "回到身體", "移動", "上升 / 下降", "加速", "投下掛載", "按住：引爆",
            "修理", "拆取零件", "撿起無人機", "掛上", "更換電池",
            "懸停", "跟隨", "環繞", "鳥瞰", "返航", "已損壞", "手動", "已降落",
            "沒有無人機", "訊號中斷", "受損", "轉向 / 鏡頭", "電量低",
        },
        ["tr"] = new[]
        {
            "Drone", "Burnunda kamera olan küçük bir dört pervaneli. Drone kumandası elindeyken uçur.",
            "Drone kumandası", "Drone'unu uçurur. Küçük ekranı drone'un sinyalini, yüksekliğini, mesafesini ve pilini gösterir.",
            "Drone'u uçur", "Uç", "Mod değiştir", "Bedene dön", "Hareket", "Yukarı / aşağı", "Hızlan", "Yükü bırak", "Basılı tut: patlat",
            "Onar", "Parçalarını sök", "Drone'u al", "Tak", "Pili değiştir",
            "Asılı kal", "Beni takip et", "Yörünge", "Kuş bakışı", "Geri dön", "Bozuk", "Manuel", "İndi",
            "Drone yok", "SİNYAL YOK", "HASARLI", "Dön / kamera", "PİL ZAYIF",
        },
        ["cs"] = new[]
        {
            "Dron", "Malá kvadrokoptéra s kamerou v nose. Vypusť ho s ovladačem dronu v rukou.",
            "Ovladač dronu", "Řídí tvůj dron. Jeho malý displej ukazuje signál, výšku, vzdálenost a baterii dronu.",
            "Vypustit dron", "Letět", "Změnit režim", "Zpět do těla", "Pohyb", "Nahoru / dolů", "Zrychlit", "Shodit náklad", "Držet: odpálit",
            "Opravit", "Rozebrat na díly", "Sebrat dron", "Připevnit", "Vyměnit baterii",
            "Vznášet se", "Sleduj mě", "Kroužit", "Z ptačí perspektivy", "Návrat", "Rozbitý", "Ruční", "Přistál",
            "Žádný dron", "ZTRÁTA SIGNÁLU", "POŠKOZENO", "Otočit / kamera", "SLABÁ BATERIE",
        },
        ["sv"] = new[]
        {
            "Drönare", "En liten quadcopter med en kamera i nosen. Skicka upp den med drönarkontrollen i händerna.",
            "Drönarkontroll", "Flyger din drönare. Den lilla skärmen visar drönarens signal, höjd, avstånd och batteri.",
            "Skicka upp drönaren", "Flyg", "Byt läge", "Tillbaka till kroppen", "Flytta", "Upp / ner", "Boost", "Släpp last", "Håll: detonera",
            "Laga", "Ta tillvara delar", "Plocka upp drönaren", "Fäst", "Byt batteri",
            "Sväva", "Följ mig", "Kretsa", "Fågelperspektiv", "Återvänd", "Trasig", "Manuell", "Landad",
            "Ingen drönare", "SIGNAL BORTA", "SKADAD", "Sväng / kamera", "LÅGT BATTERI",
        },
        ["fi"] = new[]
        {
            "Drooni", "Pieni nelikopteri, jonka nokassa on kamera. Lähetä se lentoon droonin ohjain käsissäsi.",
            "Droonin ohjain", "Lennättää drooniasi. Sen pieni näyttö näyttää droonin signaalin, korkeuden, etäisyyden ja akun.",
            "Lähetä drooni", "Lennä", "Vaihda tilaa", "Takaisin kehoon", "Liiku", "Ylös / alas", "Tehostus", "Pudota lasti", "Pidä: räjäytä",
            "Korjaa", "Pura osiksi", "Poimi drooni", "Kiinnitä", "Vaihda akku",
            "Leiju", "Seuraa minua", "Kiertele", "Lintuperspektiivi", "Palaa", "Rikki", "Käsiohjaus", "Laskeutunut",
            "Ei droonia", "EI SIGNAALIA", "VAURIOITUNUT", "Käänny / kamera", "AKKU VÄHISSÄ",
        },
    };

    public static string[] English => Packs["en"];

    static string[] _cached;
    static string _cachedCode;

    public static string[] Current
    {
        get
        {
            string code;
            try { code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "en"; }
            catch { code = "en"; }
            if (code == _cachedCode && _cached != null) return _cached;
            _cachedCode = code;
            var key = code.StartsWith("zh") && (code.Contains("Hant") || code.EndsWith("TW") || code.EndsWith("HK")) ? "zh-Hant" : code.Split('-')[0];
            return _cached = Packs.TryGetValue(code, out var p) || Packs.TryGetValue(key, out p) ? p : Packs["en"];
        }
    }

    public static string T(int i)
    {
        var p = Current;
        return i < p.Length ? p[i] : Packs["en"][i];
    }
}
