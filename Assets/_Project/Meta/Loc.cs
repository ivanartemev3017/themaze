using System.Collections.Generic;
using UnityEngine;

namespace MazeRunner
{
    /// <summary>Tiny two-language table: Russian for ru/uk/be devices, English everywhere else.</summary>
    public static class Loc
    {
#if UNITY_EDITOR
        static readonly bool ForceEn = System.IO.File.Exists("Temp/mr_en"); // store screenshots
#else
        const bool ForceEn = false;
#endif
        public static readonly bool Ru = !ForceEn && Application.systemLanguage is SystemLanguage.Russian or SystemLanguage.Ukrainian or SystemLanguage.Belarusian;

        static readonly Dictionary<string, (string en, string ru)> T = new()
        {
            ["title"]        = ("THE MAZE", "THE MAZE"),
            ["tagline"]      = ("The walls are moving.", "Стены двигаются."),
            ["play"]         = ("PLAY", "ИГРАТЬ"),
            ["levels"]       = ("LEVELS", "УРОВНИ"),
            ["daily"]        = ("DAILY MAZE", "ЛАБИРИНТ ДНЯ"),
            ["level"]        = ("LEVEL", "УРОВЕНЬ"),
            ["back"]         = ("BACK", "НАЗАД"),
            ["resume"]       = ("RESUME", "ПРОДОЛЖИТЬ"),
            ["retry"]        = ("RETRY", "ЕЩЁ РАЗ"),
            ["next"]         = ("NEXT", "ДАЛЬШЕ"),
            ["menu"]         = ("MENU", "МЕНЮ"),
            ["paused"]       = ("PAUSED", "ПАУЗА"),
            ["escaped"]      = ("ESCAPED!", "ВЫБРАЛСЯ!"),
            ["caught"]       = ("CAUGHT", "ПОЙМАН"),
            ["caught_sub"]   = ("The spider got you.", "Паук тебя настиг."),
            ["timeout"]      = ("NIGHT FELL", "НАСТУПИЛА НОЧЬ"),
            ["timeout_sub"]  = ("The maze closed before you got out.", "Лабиринт закрылся раньше, чем ты выбрался."),
            ["time"]         = ("TIME", "ВРЕМЯ"),
            ["best"]         = ("BEST", "РЕКОРД"),
            ["new_best"]     = ("NEW BEST!", "НОВЫЙ РЕКОРД!"),
            ["star_exit"]    = ("Escape the maze", "Выбраться из лабиринта"),
            ["star_par"]     = ("Escape in {0}", "Выбраться за {0}"),
            ["star_shards"]  = ("Collect all shards", "Собрать все осколки"),
            ["settings"]     = ("SETTINGS", "НАСТРОЙКИ"),
            ["sound"]        = ("Sound", "Звук"),
            ["music"]        = ("Metronome", "Метроном и фон"),
            ["vibration"]    = ("Vibration", "Вибрация"),
            ["cinema"]       = ("Cinematic moments", "Киноэффекты"),
            ["lost_it"]      = ("You lost it. Breathe.", "Оторвался. Выдыхай."),
            ["slipped"]      = ("SLIPPED THROUGH! +{0} s", "ПРОСКОЧИЛ! +{0} с"),
            ["hint_dash"]    = ("Tap the bolt to dash. It needs 7 seconds to recharge.", "Нажми на молнию — рывок. Перезарядка 7 секунд."),
            ["hint_slip"]    = ("Dare to run across the red line just before the wall rises: +3 s.", "Рискни проскочить красную линию перед самым сдвигом: +3 с."),
            ["hint_ivy"]     = ("Walls covered in ivy never move.", "Стены, заросшие плющом, никогда не двигаются."),
            ["on"]           = ("ON", "ВКЛ"),
            ["off"]          = ("OFF", "ВЫКЛ"),
            ["locked"]       = ("LOCKED", "ЗАКРЫТО"),
            ["unlock"]       = ("UNLOCK ALL", "ОТКРЫТЬ ВСЁ"),
            ["unlock_title"] = ("FULL GAME", "ПОЛНАЯ ВЕРСИЯ"),
            ["unlock_body"]  = ("Three more worlds: the Sewers, the Sands and the Clockwork. 90 levels, one purchase, yours forever.",
                                "Ещё три мира: Канализация, Пески и Механизм. 90 уровней, одна покупка — навсегда."),
            ["restore"]      = ("RESTORE", "ВОССТАНОВИТЬ"),
            ["store_wait"]   = ("Store is not ready yet. Try again in a moment.", "Магазин ещё не готов. Попробуйте чуть позже."),
            ["thanks"]       = ("Thank you! Everything is unlocked.", "Спасибо! Всё открыто."),
            ["trial"]        = ("{0} levels free", "{0} уровня бесплатно"),
            ["trial_hint"]   = ("The Sewers are open: {0} levels free!", "Канализация открыта: {0} уровня бесплатно!"),
            ["left_exit"]    = ("The exit was only", "До выхода оставалось"),
            ["left_key"]     = ("The key was only", "До ключа оставалось"),
            ["metres"]       = ("{0} m", "{0} м"),
            ["closer"]       = ("Closer than last time!", "Ближе, чем в прошлый раз!"),
            ["way_closed"]   = ("The way is shut. RUN!", "Путь закрыт. БЕГИ!"),
            ["hint_eye"]     = ("The eye button brings the camera behind your shoulder.", "Кнопка с глазом опускает камеру за плечо."),
            ["card0"]        = ("THE WIDOW", "ВДОВА"),
            ["card_sub0"]    = ("Hasn't eaten since Tuesday.", "Не ела с прошлого вторника."),
            ["card1"]        = ("THE PLUMBER", "САНТЕХНИК"),
            ["card_sub1"]    = ("Eight legs. No appointments.", "Восемь ног. Без записи."),
            ["card2"]        = ("THE HOSTESS", "ХОЗЯЙКА ПЕСКОВ"),
            ["card_sub2"]    = ("So glad you could stay for dinner.", "Рада, что ты останешься на ужин."),
            ["menu_full"]    = ("FULL GAME", "ПОЛНАЯ ВЕРСИЯ"),
            ["world_new"]    = ("A NEW WORLD IS OPEN", "НОВЫЙ МИР ОТКРЫТ"),
            ["world_sub"]    = ("Beneath the stone maze lie the Sewers: darker, faster, wetter. The first {0} levels are free.",
                                "Под каменным лабиринтом лежит Канализация: темнее, быстрее, глубже. Первые {0} уровня бесплатно."),
            ["world_price"]  = ("All 90 levels of three new worlds: {0}, forever", "Все 90 уровней трёх новых миров: {0}, навсегда"),
            ["world_try"]    = ("TRY FOR FREE", "ПОПРОБОВАТЬ БЕСПЛАТНО"),
            ["later"]        = ("LATER", "ПОЗЖЕ"),
            ["run"]          = ("RUN!", "БЕГИ!"),
            ["ch0"]          = ("STONE MAZE", "КАМЕННЫЙ ЛАБИРИНТ"),
            ["ch1"]          = ("THE SEWERS", "КАНАЛИЗАЦИЯ"),
            ["ch3"]          = ("THE CLOCKWORK", "МЕХАНИЗМ"),
            ["hint_wheel"]   = ("The dials turn with everyone on them. The light runs where they will go.", "Круги поворачиваются вместе с тобой. Огонь бежит туда, куда повернёт."),
            ["card3"]        = ("THE APPRENTICE", "ПОДМАСТЕРЬЕ"),
            ["card_sub3"]    = ("The Keeper is expecting you.", "Часовщица тебя уже ждёт."),
            ["card4"]        = ("THE KEEPER OF HOURS", "ЧАСОВЩИЦА"),
            ["card_sub4"]    = ("You are late.", "Ты опаздываешь."),
            ["hint_boss"]    = ("At every strike the Keeper hears where you are. Keep moving!", "С каждым ударом Часовщица слышит, где ты. Не стой!"),
            ["boss_rush"]    = ("The key is out. The clock has gone mad. RUN!", "Ключ у тебя. Часы сошли с ума. БЕГИ!"),
            ["boss_won"]     = ("THE CLOCK HAS STOPPED", "ЧАСЫ ОСТАНОВИЛИСЬ"),
            ["boss_caught"]  = ("Right on time.", "Точно по расписанию."),
            ["ch2"]          = ("THE SANDS", "ПЕСКИ"),
            ["daily_sub"]    = ("A new maze every day. Streak: {0}", "Новый лабиринт каждый день. Серия: {0}"),
            ["daily_best"]   = ("Today's best: {0}", "Лучшее сегодня: {0}"),
            ["shift_soon"]   = ("The walls are about to move!", "Стены сейчас сдвинутся!"),
            ["need_key"]     = ("The gate is locked. Find the key!", "Ворота заперты. Найди ключ!"),
            ["got_key"]      = ("Key found! The gate is open.", "Ключ найден! Ворота открыты."),
            ["time_bonus"]   = ("+{0} seconds", "+{0} секунд"),
            ["freeze"]       = ("Spiders frozen!", "Пауки заморожены!"),
            ["shard"]        = ("Shard {0}/{1}", "Осколок {0}/{1}"),
            ["hint_move"]    = ("Drag anywhere to run. Find the glowing gate.", "Веди пальцем, чтобы бежать. Найди светящиеся ворота."),
            ["hint_shift"]   = ("Red floor = a wall will rise. Blue = a path opens.", "Красный пол — тут вырастет стена. Синий — откроется проход."),
            ["hint_enemy"]   = ("A spider! It sees along corridors — break line of sight.", "Паук! Он видит вдоль коридоров — уходи за угол."),
            ["hint_key"]     = ("This gate needs a key. Look for the golden light.", "Этим воротам нужен ключ. Ищи золотой свет."),
            ["hint_items"]   = ("Hourglass gives time. Crystal freezes spiders.", "Песочные часы дают время. Кристалл замораживает пауков."),
            ["chapter_done"] = ("Chapter complete!", "Глава пройдена!"),
            ["escape"]       = ("ESCAPE", "ПОБЕГ"),
            ["escape_new"]   = ("Endless run", "Бесконечный забег"),
            ["escape_best"]  = ("Best: {0}", "Рекорд: {0}"),
            ["escape_over"]  = ("RUN OVER", "ПОБЕГ ОКОНЧЕН"),
            ["escape_mazes"] = ("mazes escaped", "лабиринтов пройдено"),
            ["escape_again"] = ("NEW RUN", "НОВЫЙ ЗАБЕГ"),
            ["maze_n"]       = ("Maze {0}", "Лабиринт {0}"),
            ["hint_escape"]  = ("Every exit leads to a new maze. Time carries over, shards add +3 s.",
                                "Каждый выход ведёт в новый лабиринт. Время копится, осколки дают +3 с."),
            ["skins"]        = ("LOOKS", "ОБРАЗЫ"),
            ["skins_title"]  = ("RUNNER LOOKS", "ОБРАЗЫ БЕГУНА"),
            ["skins_sub"]    = ("Earned with stars and escape runs.  Stars: {0}  ·  Best escape: {1}",
                                "Открываются за звёзды и побеги.  Звёзд: {0}  ·  Рекорд побега: {1}"),
            ["skin_on"]      = ("SELECTED", "ВЫБРАН"),
            ["skin_pick"]    = ("Tap to wear", "Надеть"),
            ["skin_need_stars"]  = ("Need {0} stars", "Нужно {0} звёзд"),
            ["skin_need_escape"] = ("Escape {0} mazes in one run", "Пройди {0} лабиринтов за побег"),
            ["skin_new"]     = ("New look unlocked: {0}!", "Новый образ открыт: {0}!"),
            ["skin_runner"]  = ("Runner", "Бегун"),
            ["skin_moon"]    = ("Moonlight", "Лунный свет"),
            ["skin_emerald"] = ("Emerald", "Изумруд"),
            ["skin_ember"]   = ("Ember", "Пламя"),
            ["skin_violet"]  = ("Violet", "Фиалка"),
            ["skin_frost"]   = ("Frost", "Иней"),
            ["skin_gold"]    = ("Gold", "Золото"),
            ["skin_fugitive"]= ("Fugitive", "Беглец"),
            ["skin_shadow"]  = ("Shadow", "Тень"),
        };

        public static string Get(string key)
        {
            if (!T.TryGetValue(key, out var v)) return key;
            return Ru ? v.ru : v.en;
        }

        public static string F(string key, params object[] args) => string.Format(Get(key), args);

        public static string Time(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int m = (int)(seconds / 60f), s = (int)(seconds % 60f);
            return $"{m}:{s:00}";
        }
    }
}
