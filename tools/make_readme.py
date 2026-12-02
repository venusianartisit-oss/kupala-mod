# Генерує README.md (uk), README.en.md, README.pl.md, README.ru.md з одного шаблону.
# Запуск: python3 tools/make_readme.py  (з кореня репозиторію)
import os

REPO = 'https://github.com/venusianartisit-oss/kupala-mod'
FILES = {'uk': 'README.md', 'en': 'README.en.md', 'pl': 'README.pl.md', 'ru': 'README.ru.md'}
LANGS = [('uk', '🇺🇦 Українська'), ('en', '🇬🇧 English'), ('pl', '🇵🇱 Polski'), ('ru', 'Русский')]

# (ids спрайтів, назви uk/en/pl/ru)
CREATURES = [
    ([363, 364], 'Полудниця · Опівнічниця', 'Noon Wraith · Midnight Wraith', 'Poludnica · Polnocnica', 'Полудница · Полуночница'),
    ([365, 366], 'Мавка · Навка', 'Mavka · Navka', 'Mawka · Nawka', 'Мавка · Навка'),
    ([367, 368, 369], 'Вовкулака · Вовк · Перевертень', 'Vovkulaka · Wolf · Shapeshifter', 'Wilkolak · Wilk · Polwilk', 'Волколак · Волк · Оборотень'),
    ([370, 371], 'Лісовик · Пущевик', 'Lisovyk · Pushchevyk', 'Leszy · Puszczanin', 'Лесовик · Пущевик'),
    ([372, 373], 'Шляхтич · Чорнокнижник', 'Nobleman · Warlock', 'Szlachcic · Czarnoksieznik', 'Шляхтич · Чернокнижник'),
    ([374, 375, 377], 'Вій · Залізний Вій · Нічний Вій', 'Viy · Iron Viy · Night Viy', 'Wij · Zelazny Wij · Nocny Wij', 'Вий · Железный Вий · Ночной Вий'),
    ([376], 'Кревні брати', 'Blood Brothers', 'Bracia Krwi', 'Кровные братья'),
    ([378, 379, 380, 381], 'Учні Котигорошка · Вернидуба · Крутивуса · Вернигори', 'Pupils of Kotyhoroshko · Vernydub · Krutyvus · Vernyhora', 'Uczniowie Kotyhoroszka · Wernyduba · Krutywusa · Wernyhory', 'Ученики Покатигорошка · Вернидуба · Крутиуса · Вернигоры'),
    ([383, 384, 385, 386], 'Змії: Вишиванковий · Очеретяний · Великий Полоз · Кожушаний', 'Serpents: Embroidered · Reed · Great Poloz · Sheepskin', 'Zmije: Haftowany · Trzcinowy · Wielki Poloz · Kozuchowy', 'Змеи: Вышиванковый · Камышовый · Великий Полоз · Кожушаный'),
]

T = {
 'uk': dict(
  tagline='Українське місто для Heroes of Might and Magic III',
  download='⬇ Завантажити',
  pitch='**Купала** — нове місто для Heroes of Might and Magic III, зібране з українських казок і повір\'їв: мавки й полудниці, вовкулаки й Вій, учні казкових богатирів і змії з вишиванковим візерунком. Мод працює на **HoMM 3 ERA 2.175** і повністю перекладений українською.',
  toc='Зміст', s_about='Про що мод', s_town='Місто', s_creatures='Істоти', s_heroes='Герої', s_art='Арт', s_install='Встановлення', s_faq='Питання', s_dev='Для розробників', s_credits='Подяки',
  about='Ніч на Івана Купала — найчарівніша ніч року: цвіте папороть, відьми злітаються на Лису гору, а в лісах прокидається нечисть. Саме з цієї ночі виросло місто Купала — навколо Світового дерева, Лисої гори, шинку та ярмарку.',
  features=['**Нове місто** — свій екран міста, будівлі й укріплення, що ростуть разом із ним',
            '**Понад 20 нових істот** — з власною графікою в бою',
            '**Командир Джура** — повідомлення, здібності й біографії українською',
            '**Свої герої** — фігурки на мапі пригод і портрети',
            '**Повний переклад гри українською**, а також English і Polski',
            '**Установник і Kupala.exe** — ставить, перевіряє і чисто видаляє мод'],
  town_cap='Місто Купала вночі', growth_cap='Укріплення ростуть: від городища до замку', bld_cap='Будівлі міста',
  cr_intro='Усі істоти намальовані заново й мають власні бойові спрайти.',
  heroes_cap='Герої на мапі пригод і їхні портрети',
  art_cap='Концепт-арт змиїв',
  need='Що потрібно', need_items=['**Heroes of Might and Magic III** (Complete / Shadow of Death) — своя копія гри, тут її немає', '**HoMM 3 ERA 2.175**, встановлена поверх гри', 'Windows 7–11'],
  steps=['Завантажте `Kupala_1.0.4_Setup.exe` з розділу [Releases](%s/releases/latest).' % REPO,
         'Закрийте гру і HD_Launcher, запустіть установник.',
         'Вкажіть папку гри з ERA, виберіть мову, натисніть **«Встановити»**.',
         'Запускайте гру через **Kupala.exe** у папці гри.'],
  after='Мова гри: Kupala.exe → «Гра» → «Мова гри». Перевірка файлів: Kupala.exe → «Перевірка». Видалення: запустіть установник ще раз → «Видалити Купалу».',
  faq=[('Гра в комплекті?', 'Ні. Heroes III, WoG і ERA належать їхнім авторам, тому тут лише мод. Потрібна своя копія гри.'),
       ('Можна грати без Купали?', 'Так: у Kupala.exe є кнопки «Грати з Купалою» і «Грати без Купали».'),
       ('Мод зламає мою гру?', 'Установник замінює файл гри тільки тоді, коли він збігається з очікуваною версією. Ваші змінені файли він зберігає в резервну копію, а при видаленні повертає все як було.'),
       ('Знайшли помилку?', 'Напишіть у [Issues](%s/issues): що сталося, версія мода, скриншот.' % REPO)],
  dev='Тексти гри, вихідний код установника, Kupala.exe і збирача — у цьому репозиторії. Як зібрати самому: [docs/BUILD.md](docs/BUILD.md). Зміни між версіями: [CHANGELOG.md](CHANGELOG.md).',
  credits='**HoMM 3 ERA** — Berserker і спільнота ERA · **In the Wake of Gods** — WoG Team · **Heroes of Might and Magic III** — New World Computing / 3DO, права на гру — Ubisoft. Мод некомерційний і не пов\'язаний з правовласниками гри.',
  status='Версія 1.0.4 перевірена в грі: ціна «Нічного Вія», вікна Джури, біографії героїв — українською і правильно.'),
 'en': dict(
  tagline='A Ukrainian town for Heroes of Might and Magic III',
  download='⬇ Download',
  pitch='**Kupala** is a new town for Heroes of Might and Magic III, built from Ukrainian fairy tales and folklore: mavkas and noon wraiths, werewolves and Viy, pupils of fairy-tale heroes and serpents with embroidery patterns. It runs on **HoMM 3 ERA 2.175**.',
  toc='Contents', s_about='About', s_town='Town', s_creatures='Creatures', s_heroes='Heroes', s_art='Art', s_install='Installation', s_faq='FAQ', s_dev='For developers', s_credits='Credits',
  about='Kupala Night is the most magical night of the year in Ukrainian tradition: the fern blooms, witches fly to Bald Mountain, and forest spirits wake up. The town of Kupala grew out of that night — around the World Tree, Bald Mountain, the tavern and the fair.',
  features=['**A new town** — its own town screen, buildings and fortifications that grow with it',
            '**20+ new creatures** — with their own battle sprites',
            '**Commander (Dzhura)** — messages, abilities and biographies in Ukrainian',
            '**Own heroes** — adventure map figures and portraits',
            '**Game languages:** Ukrainian, English, Polish',
            '**Installer and Kupala.exe** — install, verify and cleanly remove the mod'],
  town_cap='The town of Kupala at night', growth_cap='Fortifications grow: from hillfort to castle', bld_cap='Town buildings',
  cr_intro='Every creature is drawn from scratch and has its own battle sprite.',
  heroes_cap='Heroes on the adventure map and their portraits',
  art_cap='Serpent concept art',
  need='Requirements', need_items=['**Heroes of Might and Magic III** (Complete / Shadow of Death) — your own copy, it is not included', '**HoMM 3 ERA 2.175** installed on top of the game', 'Windows 7–11'],
  steps=['Download `Kupala_1.0.4_Setup.exe` from [Releases](%s/releases/latest).' % REPO,
         'Close the game and HD_Launcher, run the installer.',
         'Choose your ERA game folder and language, click **«Встановити»** (Install).',
         'Start the game with **Kupala.exe** in the game folder.'],
  after='Language: Kupala.exe → «Гра» → «Мова гри» (English / Polski). File check: Kupala.exe → «Перевірка». Uninstall: run the installer again → «Видалити Купалу».',
  faq=[('Is the game included?', 'No. Heroes III, WoG and ERA belong to their authors, so this is the mod only. You need your own copy of the game.'),
       ('Can I play without Kupala?', 'Yes: Kupala.exe has «Грати з Купалою» (play with Kupala) and «Грати без Купали» (play without) buttons.'),
       ('Will it break my game?', 'The installer replaces a game file only if it matches the expected version. Files you changed are backed up, and uninstalling restores everything.'),
       ('Found a bug?', 'Open an [issue](%s/issues): what happened, mod version, a screenshot.' % REPO)],
  dev='Game texts and the source code of the installer, Kupala.exe and the bundler are in this repository. How to build: [docs/BUILD.md](docs/BUILD.md). Changes: [CHANGELOG.md](CHANGELOG.md).',
  credits='**HoMM 3 ERA** — Berserker and the ERA community · **In the Wake of Gods** — WoG Team · **Heroes of Might and Magic III** — New World Computing / 3DO, rights owned by Ubisoft. Non-commercial fan mod, not affiliated with the rights holders.',
  status='Version 1.0.4 has been tested in-game: Night Viy cost, commander messages and hero biographies are correct.'),
 'pl': dict(
  tagline='Ukraińskie miasto do Heroes of Might and Magic III',
  download='⬇ Pobierz',
  pitch='**Kupala** to nowe miasto do Heroes of Might and Magic III, zbudowane z ukraińskich baśni i wierzeń: mawki i południce, wilkołaki i Wij, uczniowie baśniowych bohaterów i żmije we wzory haftu. Działa na **HoMM 3 ERA 2.175**.',
  toc='Spis treści', s_about='O modzie', s_town='Miasto', s_creatures='Stworzenia', s_heroes='Bohaterowie', s_art='Grafika', s_install='Instalacja', s_faq='Pytania', s_dev='Dla twórców', s_credits='Podziękowania',
  about='Noc Kupały to najbardziej magiczna noc w roku: kwitnie paproć, czarownice zlatują się na Łysą Górę, a w lasach budzą się duchy. Z tej nocy wyrosło miasto Kupala — wokół Drzewa Świata, Łysej Góry, szynku i jarmarku.',
  features=['**Nowe miasto** — własny ekran miasta, budynki i umocnienia, które rosną razem z nim',
            '**Ponad 20 nowych stworzeń** — z własną grafiką w bitwie',
            '**Dowódca (Dżura)** — komunikaty, umiejętności i biografie po ukraińsku',
            '**Własni bohaterowie** — figurki na mapie przygód i portrety',
            '**Języki gry:** ukraiński, angielski, polski',
            '**Instalator i Kupala.exe** — instalacja, sprawdzanie i czyste usuwanie moda'],
  town_cap='Miasto Kupala nocą', growth_cap='Umocnienia rosną: od grodziska do zamku', bld_cap='Budynki miasta',
  cr_intro='Każde stworzenie jest narysowane od nowa i ma własny sprite bitewny.',
  heroes_cap='Bohaterowie na mapie przygód i ich portrety',
  art_cap='Szkice koncepcyjne żmijów',
  need='Wymagania', need_items=['**Heroes of Might and Magic III** (Complete / Shadow of Death) — własna kopia gry, nie ma jej tutaj', '**HoMM 3 ERA 2.175** zainstalowana na grze', 'Windows 7–11'],
  steps=['Pobierz `Kupala_1.0.4_Setup.exe` z [Releases](%s/releases/latest).' % REPO,
         'Zamknij grę i HD_Launcher, uruchom instalator.',
         'Wskaż folder gry z ERA, wybierz język, kliknij **«Встановити»** (Instaluj).',
         'Uruchamiaj grę przez **Kupala.exe** w folderze gry.'],
  after='Język: Kupala.exe → «Гра» → «Мова гри» (Polski). Sprawdzenie plików: Kupala.exe → «Перевірка». Usuwanie: uruchom instalator ponownie → «Видалити Купалу».',
  faq=[('Czy gra jest w zestawie?', 'Nie. Heroes III, WoG i ERA należą do ich autorów, więc tutaj jest tylko mod. Potrzebna jest własna kopia gry.'),
       ('Czy można grać bez Kupały?', 'Tak: Kupala.exe ma przyciski «Грати з Купалою» (z Kupałą) i «Грати без Купали» (bez Kupały).'),
       ('Czy mod zepsuje grę?', 'Instalator podmienia plik gry tylko wtedy, gdy zgadza się z oczekiwaną wersją. Zmienione przez ciebie pliki trafiają do kopii zapasowej, a odinstalowanie przywraca wszystko.'),
       ('Znalazłeś błąd?', 'Napisz w [Issues](%s/issues): co się stało, wersja moda, zrzut ekranu.' % REPO)],
  dev='Teksty gry i kod źródłowy instalatora, Kupala.exe i bundlera są w tym repozytorium. Jak zbudować: [docs/BUILD.md](docs/BUILD.md). Zmiany: [CHANGELOG.md](CHANGELOG.md).',
  credits='**HoMM 3 ERA** — Berserker i społeczność ERA · **In the Wake of Gods** — WoG Team · **Heroes of Might and Magic III** — New World Computing / 3DO, prawa do gry — Ubisoft. Niekomercyjny mod fanowski, niezwiązany z właścicielami praw.',
  status='Wersja 1.0.4 została sprawdzona w grze: koszt Nocnego Wija, komunikaty dowódcy i biografie bohaterów są poprawne.'),
 'ru': dict(
  tagline='Украинский город для Heroes of Might and Magic III',
  download='⬇ Скачать',
  pitch='**Купала** — новый город для Heroes of Might and Magic III, собранный из украинских сказок и поверий: мавки и полудницы, волколаки и Вий, ученики сказочных богатырей и змеи с вышиванковым узором. Работает на **HoMM 3 ERA 2.175**.',
  toc='Содержание', s_about='О моде', s_town='Город', s_creatures='Существа', s_heroes='Герои', s_art='Арт', s_install='Установка', s_faq='Вопросы', s_dev='Для разработчиков', s_credits='Благодарности',
  about='Ночь на Ивана Купалу — самая волшебная ночь года: цветёт папоротник, ведьмы слетаются на Лысую гору, а в лесах просыпается нечисть. Из этой ночи и вырос город Купала — вокруг Мирового древа, Лысой горы, шинка и ярмарки.',
  features=['**Новый город** — свой экран города, постройки и укрепления, которые растут вместе с ним',
            '**Больше 20 новых существ** — со своей графикой в бою',
            '**Командир Джура** — сообщения, способности и биографии на украинском',
            '**Свои герои** — фигурки на карте приключений и портреты',
            '**Языки игры:** украинский, английский, польский',
            '**Установщик и Kupala.exe** — ставит, проверяет и чисто удаляет мод'],
  town_cap='Город Купала ночью', growth_cap='Укрепления растут: от городища до замка', bld_cap='Постройки города',
  cr_intro='Все существа нарисованы заново и имеют свои боевые спрайты.',
  heroes_cap='Герои на карте приключений и их портреты',
  art_cap='Концепт-арт змеев',
  need='Что нужно', need_items=['**Heroes of Might and Magic III** (Complete / Shadow of Death) — своя копия игры, здесь её нет', '**HoMM 3 ERA 2.175**, установленная поверх игры', 'Windows 7–11'],
  steps=['Скачайте `Kupala_1.0.4_Setup.exe` из [Releases](%s/releases/latest).' % REPO,
         'Закройте игру и HD_Launcher, запустите установщик.',
         'Укажите папку игры с ERA, выберите язык, нажмите **«Встановити»** (Установить).',
         'Запускайте игру через **Kupala.exe** в папке игры.'],
  after='Язык: Kupala.exe → «Гра» → «Мова гри». Проверка файлов: Kupala.exe → «Перевірка». Удаление: запустите установщик ещё раз → «Видалити Купалу».',
  faq=[('Игра в комплекте?', 'Нет. Heroes III, WoG и ERA принадлежат их авторам, поэтому здесь только мод. Нужна своя копия игры.'),
       ('Можно играть без Купалы?', 'Да: в Kupala.exe есть кнопки «Грати з Купалою» (с Купалой) и «Грати без Купали» (без Купалы).'),
       ('Мод сломает игру?', 'Установщик заменяет файл игры, только если он совпадает с ожидаемой версией. Изменённые вами файлы сохраняются в резервную копию, а при удалении всё возвращается как было.'),
       ('Нашли ошибку?', 'Напишите в [Issues](%s/issues): что случилось, версия мода, скриншот.' % REPO)],
  dev='Тексты игры и исходный код установщика, Kupala.exe и сборщика — в этом репозитории. Как собрать: [docs/BUILD.md](docs/BUILD.md). Изменения: [CHANGELOG.md](CHANGELOG.md).',
  credits='**HoMM 3 ERA** — Berserker и сообщество ERA · **In the Wake of Gods** — WoG Team · **Heroes of Might and Magic III** — New World Computing / 3DO, права на игру — Ubisoft. Некоммерческий фанатский мод, не связан с правообладателями.',
  status='Версия 1.0.4 проверена в игре: цена «Ночного Вия», сообщения командира и биографии героев — правильные.'),
}

BADGES = ('<a href="{r}/releases/latest"><img src="https://img.shields.io/badge/version-1.0.4-c8963e?style=for-the-badge" alt="version"></a> '
          '<img src="https://img.shields.io/badge/HoMM3-ERA_2.175-6b2f1a?style=for-the-badge" alt="ERA"> '
          '<img src="https://img.shields.io/badge/lang-UA_%7C_EN_%7C_PL-1f4e8c?style=for-the-badge" alt="languages"> '
          '<img src="https://img.shields.io/badge/Windows-7–11-3d5a2a?style=for-the-badge" alt="Windows">').format(r=REPO)

def anchor(s):
    return s


def build(lang):
    t = T[lang]
    L = []
    L.append('<p align="center"><img src="docs/img/banner.jpg" alt="Kupala" width="100%"></p>\n')
    L.append('<p align="center"><b>' + t['tagline'] + '</b></p>\n')
    L.append('<p align="center">' + BADGES + '</p>\n')
    sw = ' · '.join(('<b>%s</b>' % n) if c == lang else '<a href="%s">%s</a>' % (FILES[c], n) for c, n in LANGS)
    L.append('<p align="center">' + sw + '</p>\n')
    L.append('<p align="center"><a href="%s/releases/latest"><img src="https://img.shields.io/badge/%s-Kupala_1.0.4_Setup.exe-e0a030?style=for-the-badge" alt="download" height="40"></a></p>\n' % (REPO, t['download'].replace(' ', '_').replace('-', '--')))
    L.append(t['pitch'] + '\n')
    L.append('> ℹ️ ' + t['status'] + '\n')
    secs = [('about', t['s_about']), ('town', t['s_town']), ('creatures', t['s_creatures']), ('heroes', t['s_heroes']),
            ('art', t['s_art']), ('install', t['s_install']), ('faq', t['s_faq']), ('dev', t['s_dev']), ('credits', t['s_credits'])]
    L.append('**' + t['toc'] + ':** ' + ' · '.join('[%s](#%s)' % (n, a) for a, n in secs) + '\n')

    L.append('<h2 id="about">🌿 %s</h2>\n' % t['s_about'])
    L.append(t['about'] + '\n')
    L.append('\n'.join('- ' + f for f in t['features']) + '\n')

    L.append('<h2 id="town">🏰 %s</h2>\n' % t['s_town'])
    L.append('<p align="center"><img src="docs/img/town.jpg" alt="%s" width="100%%"><br><sub>%s</sub></p>\n' % (t['town_cap'], t['town_cap']))
    L.append('<p align="center"><img src="docs/img/castle_growth.jpg" alt="%s" width="100%%"><br><sub>%s</sub></p>\n' % (t['growth_cap'], t['growth_cap']))
    L.append('<details><summary>%s</summary>\n\n<p align="center"><img src="docs/img/buildings.jpg" alt="%s" width="100%%"></p>\n</details>\n' % (t['bld_cap'], t['bld_cap']))

    L.append('<h2 id="creatures">⚔️ %s</h2>\n' % t['s_creatures'])
    L.append('<p align="center"><img src="docs/img/bestiary.jpg" alt="%s" width="100%%"></p>\n' % t['s_creatures'])
    L.append(t['cr_intro'] + '\n')
    col = {'uk': 1, 'en': 2, 'pl': 3, 'ru': 4}[lang]
    rows = ['<table>']
    for c in CREATURES:
        imgs = ''.join('<img src="docs/img/cr/%d.png" width="120" alt="">' % i for i in c[0])
        rows.append('<tr><td align="center">%s</td><td><b>%s</b></td></tr>' % (imgs, c[col]))
    rows.append('</table>')
    L.append('\n'.join(rows) + '\n')

    L.append('<h2 id="heroes">🛡️ %s</h2>\n' % t['s_heroes'])
    L.append('<p align="center"><img src="docs/img/heroes.png" alt="%s" width="60%%"><br><sub>%s</sub></p>\n' % (t['heroes_cap'], t['heroes_cap']))

    L.append('<h2 id="art">🎨 %s</h2>\n' % t['s_art'])
    L.append('<p align="center"><img src="docs/img/art_serpent_blue.jpg" width="32%"> <img src="docs/img/art_serpent_red.jpg" width="32%"> <img src="docs/img/art_serpent_cherry.jpg" width="32%"><br><sub>' + t['art_cap'] + '</sub></p>\n')

    L.append('<h2 id="install">📦 %s</h2>\n' % t['s_install'])
    L.append('**' + t['need'] + '**\n')
    L.append('\n'.join('- ' + x for x in t['need_items']) + '\n')
    L.append('\n'.join('%d. %s' % (k + 1, s) for k, s in enumerate(t['steps'])) + '\n')
    L.append(t['after'] + '\n')

    L.append('<h2 id="faq">❓ %s</h2>\n' % t['s_faq'])
    for q, a in t['faq']:
        L.append('<details><summary><b>%s</b></summary>\n\n%s\n</details>\n' % (q, a))

    L.append('<h2 id="dev">🛠️ %s</h2>\n' % t['s_dev'])
    L.append(t['dev'] + '\n')

    L.append('<h2 id="credits">🙏 %s</h2>\n' % t['s_credits'])
    L.append(t['credits'] + '\n')
    return '\n'.join(L)


if __name__ == '__main__':
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    for lang, fn in FILES.items():
        with open(os.path.join(root, fn), 'w', encoding='utf-8', newline='\n') as f:
            f.write(build(lang))
        print('wrote', fn)
