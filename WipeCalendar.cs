using Oxide.Core;
using Oxide.Game.Rust.Cui;
using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Wipe Calendar", "r7kcs", "1.2.0")]
    [Description("UI календарь вайпов с перелистыванием месяцев и разделением на Глобал и Вайп карты")]
    public class WipeCalendar : RustPlugin
    {
        private Configuration config;
        private const string UIName = "WipeCalendarUI";

        public class WipeInfo
        {
            [JsonProperty("Время вайпа (например: 15:00)")]
            public string Time { get; set; } = "15:00";

            [JsonProperty("Тип вайпа (global - красный, map - зеленый)")]
            public string Type { get; set; } = "map";
        }

        private class Configuration
        {
            [JsonProperty("Название сервера (заголовок)")]
            public string ServerTitle { get; set; } = "Rustfun X50";

            [JsonProperty("Текст легенды: Вайп карты (зеленый)")]
            public string TextMapWipe { get; set; } = "Просто вайп карты";

            [JsonProperty("Текст легенды: Глобальный вайп (красный)")]
            public string TextGlobalWipe { get; set; } = "Глобальные вайпы";

            [JsonProperty("Расписание вайпов (Формат: Год_Месяц -> День -> Настройки)")]
            public Dictionary<string, Dictionary<int, WipeInfo>> MonthlyWipes { get; set; } = new Dictionary<string, Dictionary<int, WipeInfo>>();

            // Старое поле для миграции данных
            [JsonProperty("Расписание вайпов на месяц (День: Настройки)", NullValueHandling = NullValueHandling.Ignore)]
            public Dictionary<int, WipeInfo> WipeDays { get; set; }
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                config = Config.ReadObject<Configuration>();
                if (config == null) throw new Exception();

                // Миграция со старой версии конфига 1.1.0 на новую структуру
                if (config.WipeDays != null && config.WipeDays.Count > 0)
                {
                    string currentKey = $"{DateTime.Now.Year}_{DateTime.Now.Month}";
                    if (!config.MonthlyWipes.ContainsKey(currentKey))
                    {
                        config.MonthlyWipes[currentKey] = new Dictionary<int, WipeInfo>(config.WipeDays);
                    }
                    config.WipeDays = null; // Удаляем старое поле, чтобы не засорять JSON
                    SaveConfig();
                }
            }
            catch
            {
                LoadDefaultConfig();
            }
            SaveConfig();
        }

        protected override void LoadDefaultConfig()
        {
            var now = DateTime.Now;
            string currentMonthKey = $"{now.Year}_{now.Month}";
            var nextMonth = now.AddMonths(1);
            string nextMonthKey = $"{nextMonth.Year}_{nextMonth.Month}";

            config = new Configuration
            {
                MonthlyWipes = new Dictionary<string, Dictionary<int, WipeInfo>>
                {
                    {
                        currentMonthKey, new Dictionary<int, WipeInfo>
                        {
                            { 4, new WipeInfo { Time = "21:00", Type = "global" } },
                            { 11, new WipeInfo { Time = "15:00", Type = "map" } }
                        }
                    },
                    {
                        nextMonthKey, new Dictionary<int, WipeInfo>
                        {
                            { 1, new WipeInfo { Time = "18:00", Type = "global" } }
                        }
                    }
                }
            };
        }
        
        protected override void SaveConfig() => Config.WriteObject(config);

        [ChatCommand("wipe")]
        private void WipeCommand(BasePlayer player, string command, string[] args)
        {
            // Открываем календарь на текущий год и месяц
            OpenCalendar(player, DateTime.Now.Year, DateTime.Now.Month);
        }

        [ConsoleCommand("wipe_open")]
        private void OpenConsoleCommand(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (player == null) return;

            if (arg.Args == null || arg.Args.Length < 2)
            {
                OpenCalendar(player, DateTime.Now.Year, DateTime.Now.Month);
                return;
            }

            int year, month;
            if (int.TryParse(arg.Args[0], out year) && int.TryParse(arg.Args[1], out month))
            {
                OpenCalendar(player, year, month);
            }
        }

        [ConsoleCommand("wipe_close")]
        private void CloseCommand(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (player != null) CuiHelper.DestroyUi(player, UIName);
        }

      private void OpenCalendar(BasePlayer player, int year, int month)
        {
            CuiHelper.DestroyUi(player, UIName);

            var elements = new CuiElementContainer();
            var targetTarget = new DateTime(year, month, 1);
            
            string monthName = targetTarget.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("ru-RU"));
            monthName = char.ToUpper(monthName[0]) + monthName.Substring(1);

            // Сначала вычисляем прошлый и следующий месяцы
            var prevMonth = targetTarget.AddMonths(-1);
            var nextMonth = targetTarget.AddMonths(1);

            // Главная панель
            elements.Add(new CuiPanel
            {
                Image = { Color = "0.1 0.1 0.1 0.95" },
                RectTransform = { AnchorMin = "0.3 0.15", AnchorMax = "0.7 0.8" },
                CursorEnabled = true
            }, "Overlay", UIName);

            // Заголовок — теперь здесь только крупное название месяца строго по центру
            elements.Add(new CuiLabel
            {
                Text = { Text = monthName, FontSize = 24, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.20 0.85", AnchorMax = "0.80 1.0" }
            }, UIName);

            // Кнопка "Назад" (сдвинута к левому краю панели)
            elements.Add(new CuiButton
            {
                Button = { Command = $"wipe_open {prevMonth.Year} {prevMonth.Month}", Color = "0.25 0.25 0.25 1" },
                RectTransform = { AnchorMin = "0.03 0.89", AnchorMax = "0.16 0.96" },
                Text = { Text = "< Назад", FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, UIName);

            // Кнопка "Вперед" (сдвинута ближе к кнопке закрытия, симметрично)
            elements.Add(new CuiButton
            {
                Button = { Command = $"wipe_open {nextMonth.Year} {nextMonth.Month}", Color = "0.25 0.25 0.25 1" },
                RectTransform = { AnchorMin = "0.71 0.89", AnchorMax = "0.84 0.96" },
                Text = { Text = "Вперед >", FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, UIName);

            // Кнопка закрытия "X" (на самом правом краю панели)
            elements.Add(new CuiButton
            {
                Button = { Command = "wipe_close", Color = "0.8 0.2 0.2 1" },
                RectTransform = { AnchorMin = "0.87 0.89", AnchorMax = "0.97 0.96" },
                Text = { Text = "X", FontSize = 16, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, UIName);

            DrawGrid(elements, year, month);
            DrawLegend(elements);

            CuiHelper.AddUi(player, elements);
        }



        private void DrawLegend(CuiElementContainer elements)
        {
            // Зеленый квадрат - Вайп карты
            elements.Add(new CuiPanel
            {
                Image = { Color = "0.3 0.7 0.3 0.8" }, 
                RectTransform = { AnchorMin = "0.08 0.08", AnchorMax = "0.11 0.12" }
            }, UIName);

            elements.Add(new CuiLabel
            {
                Text = { Text = $"- {config.TextMapWipe}", FontSize = 15, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.13 0.08", AnchorMax = "0.9 0.12" }
            }, UIName);

            // Красный квадрат - Глобальный вайп
            elements.Add(new CuiPanel
            {
                Image = { Color = "0.8 0.3 0.2 0.8" }, 
                RectTransform = { AnchorMin = "0.08 0.02", AnchorMax = "0.11 0.06" }
            }, UIName);

            elements.Add(new CuiLabel
            {
                Text = { Text = $"- {config.TextGlobalWipe}", FontSize = 15, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.13 0.02", AnchorMax = "0.9 0.06" }
            }, UIName);
        }

        private void DrawGrid(CuiElementContainer elements, int year, int month)
        {
            int daysInMonth = DateTime.DaysInMonth(year, month);
            DateTime firstDay = new DateTime(year, month, 1);
            
            int startOffset = (int)firstDay.DayOfWeek;
            startOffset = startOffset == 0 ? 6 : startOffset - 1; 

            string[] daysOfWeek = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };

            float cellW = 0.12f;
            float cellH = 0.1f;
            float startX = 0.08f;
            float startY = 0.72f;
            float spacingX = 0.005f;
            float spacingY = 0.01f;

            for (int i = 0; i < 7; i++)
            {
                float xMin = startX + (cellW + spacingX) * i;
                float xMax = xMin + cellW;
                elements.Add(new CuiLabel
                {
                    Text = { Text = daysOfWeek[i], FontSize = 16, Align = TextAnchor.MiddleCenter, Color = "0.7 0.7 0.7 1" },
                    RectTransform = { AnchorMin = $"{xMin} {startY + 0.03f}", AnchorMax = $"{xMax} {startY + 0.08f}" }
                }, UIName);
            }

            int row = 0;
            int col = startOffset;

            // Ключ для поиска вайпов в текущем отображаемом месяце
            string monthKey = $"{year}_{month}";
            Dictionary<int, WipeInfo> activeWipes = null;
            config.MonthlyWipes.TryGetValue(monthKey, out activeWipes);

            for (int day = 1; day <= daysInMonth; day++)
            {
                float xMin = startX + (cellW + spacingX) * col;
                float xMax = xMin + cellW;
                float yMax = startY - (cellH + spacingY) * row;
                float yMin = yMax - cellH;

                bool isWipe = activeWipes != null && activeWipes.ContainsKey(day);
                
                string bgColor = "0.2 0.2 0.2 0.8"; 
                string timeText = "";

                if (isWipe)
                {
                    var wipeInfo = activeWipes[day];
                    timeText = $"\n<size=12><color=#ffcc00>{wipeInfo.Time}</color></size>";
                    
                    if (wipeInfo.Type.ToLower() == "global")
                        bgColor = "0.8 0.3 0.2 0.8"; 
                    else
                        bgColor = "0.3 0.7 0.3 0.8"; 
                }

                // Дополнительно подсветим сегодняшний день тонкой рамкой/цветом, если это текущий реальный месяц
                if (DateTime.Now.Year == year && DateTime.Now.Month == month && DateTime.Now.Day == day && !isWipe)
                {
                    bgColor = "0.25 0.3 0.4 0.8"; // Синеватый оттенок для "сегодня"
                }

                string cellName = $"{UIName}_cell_{day}";

                elements.Add(new CuiPanel
                {
                    Image = { Color = bgColor },
                    RectTransform = { AnchorMin = $"{xMin} {yMin}", AnchorMax = $"{xMax} {yMax}" }
                }, UIName, cellName);

                elements.Add(new CuiLabel
                {
                    Text = { Text = $"<b>{day}</b>{timeText}", FontSize = 16, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                    RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
                }, cellName);

                col++;
                if (col > 6)
                {
                    col = 0;
                    row++;
                }
            }
        }
    }
}