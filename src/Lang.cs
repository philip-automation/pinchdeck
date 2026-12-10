using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pinchdeck
{
    /// <summary>All texts of the program. One line per text, one column per language, in the order of <see cref="Codes"/>.</summary>
    static class Lang
    {
        public static readonly string[] Codes = { "en", "ru", "uk", "de", "fr", "es", "pt", "zh", "ja" };
        public static readonly string[] Names = { "English", "Русский", "Українська", "Deutsch", "Français", "Español", "Português", "简体中文", "日本語" };

        static int current;
        /// <summary>"auto" follows Windows; anything unknown becomes English.</summary>
        public static void Use(string code)
        {
            if (string.IsNullOrEmpty(code) || code == "auto") code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            current = Math.Max(0, Array.IndexOf(Codes, code));
        }

        public static string T(string key)
        {
            string[] row;
            return Table.TryGetValue(key, out row) ? row[current] : key;
        }
        public static string T(string key, object arg) { return string.Format(T(key), arg); }

        public static IEnumerable<KeyValuePair<string, string[]>> All { get { return Table; } }

        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            { "search", new[] { "Search", "Поиск", "Пошук", "Suchen", "Rechercher", "Buscar", "Buscar", "搜索", "検索" } },
            { "nothing", new[] { "Nothing found", "Ничего не найдено", "Нічого не знайдено", "Nichts gefunden", "Aucun résultat", "Sin resultados", "Nada encontrado", "没有找到", "見つかりません" } },

            { "open", new[] { "Open", "Открыть", "Відкрити", "Öffnen", "Ouvrir", "Abrir", "Abrir", "打开", "開く" } },
            { "admin", new[] { "Run as administrator", "Запустить от имени администратора", "Запустити від імені адміністратора", "Als Administrator ausführen", "Exécuter en tant qu'administrateur", "Ejecutar como administrador", "Executar como administrador", "以管理员身份运行", "管理者として実行" } },
            { "reveal", new[] { "Show in folder", "Показать в папке", "Показати в теці", "Im Ordner anzeigen", "Afficher dans le dossier", "Mostrar en la carpeta", "Mostrar na pasta", "在文件夹中显示", "フォルダーで表示" } },
            { "hide", new[] { "Remove from grid", "Убрать из сетки", "Прибрати із сітки", "Aus dem Raster entfernen", "Retirer de la grille", "Quitar de la cuadrícula", "Remover da grade", "从网格中移除", "グリッドから外す" } },
            { "show", new[] { "Add to grid", "Добавить в сетку", "Додати до сітки", "Zum Raster hinzufügen", "Ajouter à la grille", "Añadir a la cuadrícula", "Adicionar à grade", "添加到网格", "グリッドに追加" } },
            { "uninstall", new[] { "Uninstall…", "Удалить с компьютера…", "Видалити з комп'ютера…", "Deinstallieren…", "Désinstaller…", "Desinstalar…", "Desinstalar…", "卸载…", "アンインストール…" } },
            { "add", new[] { "Add an app or file…", "Добавить программу или файл…", "Додати програму або файл…", "App oder Datei hinzufügen…", "Ajouter une app ou un fichier…", "Añadir una app o un archivo…", "Adicionar app ou arquivo…", "添加应用或文件…", "アプリやファイルを追加…" } },
            { "choose", new[] { "Choose apps…", "Выбрать программы…", "Вибрати програми…", "Apps auswählen…", "Choisir les apps…", "Elegir apps…", "Escolher apps…", "选择应用…", "アプリを選ぶ…" } },
            { "sort", new[] { "Sort A to Z", "Расставить по алфавиту", "Розставити за абеткою", "Von A bis Z sortieren", "Trier de A à Z", "Ordenar de la A a la Z", "Ordenar de A a Z", "按名称排序", "名前順に並べる" } },
            { "settings", new[] { "Settings", "Настройки", "Налаштування", "Einstellungen", "Réglages", "Ajustes", "Configurações", "设置", "設定" } },

            { "hint.hidden", new[] { "“{0}” left the grid. Search still finds it.", "«{0}» убрано. Найти его можно через поиск.", "«{0}» прибрано. Його можна знайти через пошук.", "„{0}“ ist nicht mehr im Raster. Die Suche findet es weiterhin.", "« {0} » a quitté la grille. La recherche le trouve toujours.", "«{0}» ya no está en la cuadrícula. La búsqueda aún lo encuentra.", "“{0}” saiu da grade. A busca ainda o encontra.", "“{0}”已从网格移除，仍可通过搜索找到。", "「{0}」を外しました。検索では引き続き見つかります。" } },
            { "hint.removed", new[] { "“{0}” removed.", "«{0}» убрано.", "«{0}» прибрано.", "„{0}“ entfernt.", "« {0} » retiré.", "«{0}» quitado.", "“{0}” removido.", "“{0}”已移除。", "「{0}」を外しました。" } },
            { "hint.shown", new[] { "“{0}” is in the grid.", "«{0}» теперь в сетке.", "«{0}» тепер у сітці.", "„{0}“ ist jetzt im Raster.", "« {0} » est dans la grille.", "«{0}» está en la cuadrícula.", "“{0}” está na grade.", "“{0}”已在网格中。", "「{0}」をグリッドに追加しました。" } },

            { "error.launch", new[] { "“{0}” could not be opened.", "Не удалось открыть «{0}».", "Не вдалося відкрити «{0}».", "„{0}“ konnte nicht geöffnet werden.", "Impossible d'ouvrir « {0} ».", "No se pudo abrir «{0}».", "Não foi possível abrir “{0}”.", "无法打开“{0}”。", "「{0}」を開けませんでした。" } },
            { "error.missing", new[] { "It was not found. It may have been uninstalled.", "Программа не найдена. Возможно, её удалили.", "Програму не знайдено. Можливо, її видалили.", "Nicht gefunden. Möglicherweise wurde es deinstalliert.", "Introuvable. L'app a peut-être été désinstallée.", "No se encontró. Puede que se haya desinstalado.", "Não encontrado. Talvez tenha sido desinstalado.", "未找到该应用，可能已被卸载。", "見つかりません。アンインストールされた可能性があります。" } },

            { "tab.general", new[] { "General", "Основные", "Основні", "Allgemein", "Général", "General", "Geral", "常规", "一般" } },
            { "tab.apps", new[] { "Apps", "Программы", "Програми", "Apps", "Apps", "Apps", "Apps", "应用", "アプリ" } },
            { "pinch", new[] { "Touchpad pinch", "Щипок на тачпаде", "Щипок на тачпаді", "Touchpad-Geste", "Pincement sur le pavé tactile", "Pellizco en el panel táctil", "Pinça no touchpad", "触控板捏合", "タッチパッドのピンチ" } },
            { "pinch.sub", new[] { "Four fingers together opens, apart closes", "Свести четыре пальца — открыть, развести — закрыть", "Звести чотири пальці — відкрити, розвести — закрити", "Vier Finger zusammen öffnet, auseinander schließt", "Quatre doigts : rapprocher ouvre, écarter ferme", "Cuatro dedos: juntar abre, separar cierra", "Quatro dedos: juntar abre, afastar fecha", "四指捏合打开，张开关闭", "4本指でつまむと開き、広げると閉じます" } },
            { "pinch.none", new[] { "This PC has no precision touchpad", "На этом компьютере нет точного тачпада", "На цьому комп'ютері немає точного тачпада", "Dieser PC hat kein Präzisions-Touchpad", "Ce PC n'a pas de pavé tactile de précision", "Este PC no tiene panel táctil de precisión", "Este PC não tem touchpad de precisão", "此电脑没有精确式触控板", "このPCには高精度タッチパッドがありません" } },
            { "hotkey", new[] { "Keyboard shortcut", "Сочетание клавиш", "Сполучення клавіш", "Tastenkürzel", "Raccourci clavier", "Atajo de teclado", "Atalho de teclado", "键盘快捷键", "ショートカットキー" } },
            { "hotkey.sub", new[] { "Click to change. Backspace turns it off", "Нажмите, чтобы изменить. Backspace — выключить", "Натисніть, щоб змінити. Backspace — вимкнути", "Zum Ändern klicken. Rücktaste schaltet es aus", "Cliquez pour changer. Retour arrière le désactive", "Haz clic para cambiarlo. Retroceso lo desactiva", "Clique para mudar. Backspace desativa", "点击更改，退格键关闭", "クリックで変更、Backspaceでオフ" } },
            { "hotkey.press", new[] { "Press keys…", "Нажмите клавиши…", "Натисніть клавіші…", "Tasten drücken…", "Appuyez…", "Pulsa teclas…", "Pressione…", "请按键…", "キーを押す…" } },
            { "hotkey.off", new[] { "Off", "Выкл.", "Вимк.", "Aus", "Désactivé", "Desactivado", "Desativado", "关闭", "オフ" } },
            { "hotkey.taken", new[] { "Another app already uses {0}", "{0} уже занято другой программой", "{0} уже використовує інша програма", "{0} wird bereits verwendet", "{0} est déjà utilisé", "{0} ya está en uso", "{0} já está em uso", "{0} 已被其他应用占用", "{0} は他のアプリが使用中です" } },
            { "start", new[] { "Start with Windows", "Запускать вместе с Windows", "Запускати разом із Windows", "Mit Windows starten", "Lancer avec Windows", "Iniciar con Windows", "Iniciar com o Windows", "随 Windows 启动", "Windowsと同時に起動" } },
            { "start.sub", new[] { "Ready the moment you sign in", "Готово сразу после входа", "Готово одразу після входу", "Sofort nach der Anmeldung bereit", "Prêt dès l'ouverture de session", "Listo al iniciar sesión", "Pronto assim que você entra", "登录后即可使用", "サインイン後すぐ使えます" } },
            { "size", new[] { "Icon size", "Размер значков", "Розмір значків", "Symbolgröße", "Taille des icônes", "Tamaño de los iconos", "Tamanho dos ícones", "图标大小", "アイコンのサイズ" } },
            { "size.s", new[] { "Small", "Мелкие", "Малі", "Klein", "Petite", "Pequeño", "Pequeno", "小", "小" } },
            { "size.m", new[] { "Medium", "Средние", "Середні", "Mittel", "Moyenne", "Mediano", "Médio", "中", "中" } },
            { "size.l", new[] { "Large", "Крупные", "Великі", "Groß", "Grande", "Grande", "Grande", "大", "大" } },
            { "language", new[] { "Language", "Язык", "Мова", "Sprache", "Langue", "Idioma", "Idioma", "语言", "言語" } },
            { "language.auto", new[] { "Same as Windows", "Как в Windows", "Як у Windows", "Wie Windows", "Comme Windows", "Como Windows", "Igual ao Windows", "跟随系统", "Windowsに合わせる" } },
            { "quit", new[] { "Quit", "Завершить", "Завершити", "Beenden", "Quitter", "Salir", "Sair", "退出", "終了" } },
            { "version", new[] { "Pinchdeck {0} · free and open source", "Pinchdeck {0} · бесплатно, открытый код", "Pinchdeck {0} · безкоштовно, відкритий код", "Pinchdeck {0} · kostenlos und Open Source", "Pinchdeck {0} · gratuit et open source", "Pinchdeck {0} · gratis y de código abierto", "Pinchdeck {0} · grátis e de código aberto", "Pinchdeck {0} · 免费开源", "Pinchdeck {0} · 無料・オープンソース" } },

            { "apps.sub", new[] { "Newly installed apps appear by themselves, uninstalled ones leave.", "Новые программы появляются сами, удалённые уходят.", "Нові програми з'являються самі, видалені зникають.", "Neue Apps erscheinen von selbst, deinstallierte verschwinden.", "Les nouvelles apps arrivent seules, les désinstallées partent.", "Las apps nuevas aparecen solas y las desinstaladas se van.", "Apps novos aparecem sozinhos, os desinstalados somem.", "新安装的应用会自动出现，卸载的会自动消失。", "新しいアプリは自動で現れ、削除したアプリは消えます。" } },
            { "apps.filter", new[] { "Filter", "Найти в списке", "Знайти у списку", "Filtern", "Filtrer", "Filtrar", "Filtrar", "筛选", "絞り込み" } },
            { "apps.add", new[] { "Add file…", "Добавить файл…", "Додати файл…", "Datei hinzufügen…", "Ajouter un fichier…", "Añadir archivo…", "Adicionar arquivo…", "添加文件…", "ファイルを追加…" } },
            { "apps.tool", new[] { "System tool", "Системная утилита", "Системна утиліта", "Systemwerkzeug", "Outil système", "Herramienta del sistema", "Ferramenta do sistema", "系统工具", "システムツール" } },
            { "apps.own", new[] { "Added by you", "Добавлено вами", "Додано вами", "Von dir hinzugefügt", "Ajouté par vous", "Añadido por ti", "Adicionado por você", "由你添加", "自分で追加" } },

            { "setup.tagline", new[] { "Every app, one pinch away.", "Все программы — одним щипком.", "Усі програми — одним щипком.", "Alle Apps, einen Griff entfernt.", "Toutes vos apps, d'un pincement.", "Todas tus apps, a un pellizco.", "Todos os apps, a uma pinça.", "所有应用，一捏即开。", "すべてのアプリを、ひとつまみで。" } },
            { "setup.note", new[] { "Just for you, no administrator rights. Never goes online.", "Только для вас, без прав администратора и без интернета.", "Лише для вас, без прав адміністратора та без інтернету.", "Nur für dich, ohne Administratorrechte. Geht nie online.", "Pour vous seul, sans droits d'administrateur ni internet.", "Solo para ti, sin permisos de administrador ni internet.", "Só para você, sem direitos de administrador nem internet.", "仅为你安装，无需管理员权限，从不联网。", "管理者権限は不要、通信は一切しません。" } },
            { "setup.install", new[] { "Install", "Установить", "Встановити", "Installieren", "Installer", "Instalar", "Instalar", "安装", "インストール" } },
            { "setup.update", new[] { "Update", "Обновить", "Оновити", "Aktualisieren", "Mettre à jour", "Actualizar", "Atualizar", "更新", "更新" } },
            { "setup.run", new[] { "Run without installing", "Запустить без установки", "Запустити без встановлення", "Ohne Installation starten", "Lancer sans installer", "Usar sin instalar", "Usar sem instalar", "不安装直接运行", "インストールせずに使う" } },
            { "setup.failed", new[] { "Setup did not finish: {0}", "Установка не завершена: {0}", "Встановлення не завершено: {0}", "Installation nicht abgeschlossen: {0}", "Installation inachevée : {0}", "La instalación no terminó: {0}", "A instalação não terminou: {0}", "安装未完成：{0}", "インストールが完了しませんでした: {0}" } },
            { "welcome", new[] { "You're all set", "Всё готово", "Усе готово", "Alles bereit", "Tout est prêt", "Todo listo", "Tudo pronto", "一切就绪", "準備完了" } },
            { "welcome.pin", new[] { "Right-click Pinchdeck in the Start menu and choose “Pin to taskbar”", "В меню «Пуск» нажмите Pinchdeck правой кнопкой и выберите «Закрепить на панели задач»", "У меню «Пуск» натисніть Pinchdeck правою кнопкою і виберіть «Закріпити на панелі завдань»", "Im Startmenü Rechtsklick auf Pinchdeck, dann „An Taskleiste anheften“", "Dans le menu Démarrer, clic droit sur Pinchdeck, puis « Épingler à la barre des tâches »", "En el menú Inicio, clic derecho en Pinchdeck y «Anclar a la barra de tareas»", "No menu Iniciar, clique com o botão direito no Pinchdeck e em “Fixar na barra de tarefas”", "在“开始”菜单中右键点击 Pinchdeck，选择“固定到任务栏”", "スタートメニューのPinchdeckを右クリックし「タスクバーにピン留めする」を選択" } },
            { "welcome.pinch", new[] { "Pinch with four fingers on the touchpad", "Сведите четыре пальца на тачпаде", "Зведіть чотири пальці на тачпаді", "Vier Finger auf dem Touchpad zusammenziehen", "Pincez avec quatre doigts sur le pavé tactile", "Pellizca con cuatro dedos en el panel táctil", "Faça uma pinça com quatro dedos no touchpad", "在触控板上用四指捏合", "タッチパッドを4本指でつまむ" } },
            { "welcome.key", new[] { "Press {0} anywhere", "Нажмите {0} где угодно", "Натисніть {0} будь-де", "Überall {0} drücken", "Appuyez sur {0} n'importe où", "Pulsa {0} en cualquier lugar", "Pressione {0} em qualquer lugar", "随时按 {0}", "どこでも {0} を押す" } },
            { "welcome.go", new[] { "Open Pinchdeck", "Открыть Pinchdeck", "Відкрити Pinchdeck", "Pinchdeck öffnen", "Ouvrir Pinchdeck", "Abrir Pinchdeck", "Abrir o Pinchdeck", "打开 Pinchdeck", "Pinchdeckを開く" } },
            { "remove", new[] { "Remove Pinchdeck?", "Удалить Pinchdeck?", "Видалити Pinchdeck?", "Pinchdeck entfernen?", "Supprimer Pinchdeck ?", "¿Quitar Pinchdeck?", "Remover o Pinchdeck?", "要移除 Pinchdeck 吗？", "Pinchdeckを削除しますか？" } },
            { "remove.sub", new[] { "Your apps stay exactly where they are.", "Сами программы останутся на месте.", "Самі програми залишаться на місці.", "Deine Apps bleiben unverändert.", "Vos apps restent en place.", "Tus apps se quedan como están.", "Seus apps continuam onde estão.", "你的应用不会受到影响。", "アプリ本体には影響しません。" } },
            { "remove.do", new[] { "Remove", "Удалить", "Видалити", "Entfernen", "Supprimer", "Quitar", "Remover", "移除", "削除" } },
            { "cancel", new[] { "Cancel", "Отмена", "Скасувати", "Abbrechen", "Annuler", "Cancelar", "Cancelar", "取消", "キャンセル" } },
        };
    }
}
