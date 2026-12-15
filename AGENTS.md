# Mater

Rozmawiaj z Krzysztofem po polsku. Nazwy w kodzie pisz po angielsku. Odróżniaj decyzje projektowe od hipotez. Raportuj rzeczywiste wyniki testów i ograniczenia weryfikacji.

## Projekt i zakres

Repozytorium jest bezpośrednio katalogiem projektu Unity. Uruchamiaj polecenia z katalogu zawierającego Assets, Packages i ProjectSettings. Sprawdź wersję w ProjectSettings/ProjectVersion.txt i pakiety w Packages/manifest.json. Na starcie używamy Unity 6000.7.0f1, URP, C#, Input System i Unity Pipeline 1.1.0. Zachowaj istniejące ustawienia renderowania i sprawdź Assets/InputSystem_Actions.inputactions przed dodaniem nowych akcji.

- Zacznij od git status --short. Zachowaj cudze niezapisane i niezatwierdzone zmiany, również usunięcia. Nie przywracaj samoczynnie tutoriala ani ustawień URP.
- Trzymaj nowy kod gry w Assets/Game, sceny w Assets/Scenes. Zachowuj pliki .meta i GUID. Nie edytuj Library, Temp, Logs ani generowanych plików projektu.
- Przy zadaniu diagnostycznym wykonuj tylko odczyt. Nie wchodź w Play Mode, nie zmieniaj scen, nie zapisuj assetów i nie instaluj pakietów podczas diagnostyki.

## Sprawdzenie Unity

1. W katalogu projektu wykonaj unity pipeline editors oraz unity command --project-path "$PWD".
2. Sprawdź ścieżkę projektu i osiągalność edytora. Odkryj dostępne polecenia z lokalnej listy i ich --help. Nie zakładaj nazw poleceń ani numeru portu.
3. Jeśli dostępne, odczytaj aktywną scenę, obiekty główne i błędy konsoli. Podaj, które odczyty faktycznie się udały. Samo wykrycie pakietu lub procesu nie potwierdza połączenia.
4. Przy odmowie dostępu podaj polecenie i błąd. Nie wyłączaj zabezpieczeń. Po zmianach implementacyjnych potwierdź kompilację i wykonaj odpowiednie testy, o ile dostępne.

## Kierunek gry

Tworzymy autorskie MMORPG akcji 3D na PC. Metin2 jest punktem odniesienia dla walki grupowej, grindu i handlu. Projektuj własne lokacje, postacie, animacje i zasoby. Walka ma być bardziej dynamiczna, z czytelnymi trafieniami i ograniczoną przewagą wynikającą z czasu gry.

- Żywioły mają wpływać na decyzje w walce. Propozycja pierwszej reakcji to przemoczenie i wyładowanie między pobliskimi przeciwnikami.
- Przedmioty z maksymalnie pięcioma bonusami mają wypadać bezpośrednio z potworów. Zmiana bonusów ma być trudna, a ulepszanie ma zużywać materiały z potworów.
- Konkretne szanse, krzywe progresji, ograniczenie zmiany do jednej pozycji i bonus wypoczęcia są hipotezami. Zanim je utrwalisz, porównaj symulacje krótkich i długich sesji, uwzględniając handel.

## Sterowanie padem

Od pierwszego prototypu wspieraj pada na równi z klawiaturą i myszą, z myślą o graniu na urządzeniach przenośnych ROG. Gracz powinien móc sterować postacią i kamerą, walczyć oraz obsługiwać menu, mapę i ekwipunek bez sięgania po mysz lub klawiaturę. W interfejsie zapewnij widoczne zaznaczenie, nawigację między elementami oraz możliwość zatwierdzania i cofania wyboru padem.

## Kolejność prac po zleceniu implementacji

1. Combat Playground. Osobna scena testowa, płaski teren, tymczasowa postać, kamera obracana PPM i zoom. Najpierw sprawdź ruch WASD względem kamery, następnie ruch kliknięciem. Na tym samym etapie sprawdź ruch postaci, obrót kamery i zoom na padzie.
2. Przytrzymanie spacji uruchamia czteroczęściowe combo kierunkowe. Atak może trafić wiele celów, każdy najwyżej raz na uderzenie. Dodaj krótki unik, informację o trafieniu i grupę około 20 przeciwników z aggro, HP i śmiercią. To cele prototypu do przetestowania.
3. Oddziel wejście, animacje i efekty od symulacji. Klient wysyła intencje przez IGameServer, lokalny LocalGameServer w C# zwraca stan i zdarzenia. Testuj logikę trafień niezależnie od animacji.
4. Po weryfikacji walki przejdź do wczesnego testu dwóch klientów z autorytatywnym serwerem Rust przez RemoteGameServer. Porównaj zachowanie przy RTT 50–100 ms. Serwer waliduje ruch i rozstrzyga trafienia, obrażenia, AI oraz nagrody.
5. Dopiero potem rozwijaj trwały ekwipunek, drop, ulepszanie i handel. Nie buduj wcześniej pełnej ekonomii w C#, panelu Laravel ani infrastruktury rozproszonej.

Realizuj zakres bieżącego polecenia. Ta lista jest planem projektu i sama nie uruchamia implementacji.
