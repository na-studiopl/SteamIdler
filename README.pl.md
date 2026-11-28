# SteamIdler (Nabijacz godzin)

[English](README.md) · **Polski**

Mała aplikacja na Windows, która dolicza czas gry do gier z Twojego konta Steam, gdy nie ma Cię przy komputerze, i to bez ich uruchamiania. Korzysta z klienta Steam, który już działa na komputerze, więc nigdy nie pyta o hasło.

![SteamIdler nabija kilka gier](docs/screenshot-pl.png)

*Zrzuty ekranu pokazują wymyślone gry i grafiki.*

## Funkcje

- Do 32 gier naraz.
- Cele: gra zatrzymuje się sama po wybranym czasie albo po osiągnięciu łącznej liczby godzin.
- Komputer nie zasypia, gdy coś się nabija. Ekran nadal może gasnąć.
- Po zamknięciu okna, gdy coś się nabija, aplikacja zostaje obok zegara.
- Ostatnio nabijane gry można wznowić jednym kliknięciem.
- Biblioteka z grafikami, które Steam ma już zapisane. Dowolną inną grę dodasz przez AppID albo link ze SteamDB.
- Języki: English, Deutsch, Español, Français, Polski i Українська. Przy pierwszym uruchomieniu aplikacja wybiera język Windows, a w ustawieniach można go zmienić w każdej chwili.

## Wymagania

- Windows 10 lub 11, 64-bitowy
- uruchomiony Steam z zalogowanym kontem
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64)

## Pobieranie

Pobierz `SteamIdler-win-x64.zip` z [najnowszego wydania](../../releases/latest), rozpakuj w dowolnym miejscu i uruchom `SteamIdler.exe`.

Program nie ma podpisu cyfrowego, więc Windows może pokazać okno „System Windows ochronił ten komputer”. Wybierz **Więcej informacji → Uruchom mimo to** albo zbuduj aplikację samodzielnie.

## Budowanie ze źródeł

Potrzebny jest [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). W folderze projektu uruchom:

```powershell
dotnet publish -c Release -o publish
```

Gotowa aplikacja to `publish\SteamIdler.exe`.

## Jak to działa

Dla każdej uruchomionej gry SteamIdler startuje drugą kopię samego siebie, która przez własną bibliotekę klienta Steam (`steamclient64.dll`) przedstawia się działającemu Steamowi jako ta gra. Steam traktuje to jak granie: znajomi widzą Cię w grze, a czas dolicza się do konta. Zatrzymanie gry zamyka tę kopię.

Steam przyjmuje tylko gry, które są na Twoim koncie. Pozostałe odrzuca.

Działanie zależy od układu interfejsów klienta `SteamClient018` i `STEAMAPPS_INTERFACE_VERSION008`, więc przyszła aktualizacja Steam może to zepsuć.

## Prywatność

- Bez hasła, bez klucza Steam Web API i bez własnych połączeń z siecią.
- Z instalacji Steam i jej wpisów w rejestrze aplikacja czyta: zalogowany profil, zainstalowane gry, czas gry, nazwy i grafiki gier. Pokazywane godziny to te, które Steam ostatnio zapisał na komputerze.
- W `%APPDATA%\SteamIdler` zapisuje tylko ręcznie dodane gry, ostatnio nabijany zestaw i ustawienia.

## Tłumaczenia

1. Skopiuj `lang/en.json` jako `lang/<kod>.json`, gdzie `<kod>` to dwuliterowy kod języka, np. `it`.
2. Ustaw `_name` (nazwa języka w tym języku) i `_culture` (np. `it-IT`), a potem przetłumacz wartości. Klucze i znaczniki `{0}` zostają bez zmian.
3. Sprawdź plik i zbuduj aplikację:

```powershell
powershell -ExecutionPolicy Bypass -File tools/check-languages.ps1
dotnet publish -c Release -o publish
```

Nowy język sam pojawi się w ustawieniach. Poprawki i nowe tłumaczenia (pull requesty) są mile widziane.

## Zastrzeżenie

SteamIdler nie jest powiązany z firmą Valve ani przez nią popierany. Steam to znak towarowy Valve Corporation. Korzystasz na własne ryzyko: autorzy nie odpowiadają za to, co stanie się z Twoim kontem.

## Licencja

[MIT](LICENSE)
