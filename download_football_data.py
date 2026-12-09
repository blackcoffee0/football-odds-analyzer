#!/usr/bin/env python3
"""
Pobiera historyczne wyniki i kursy z football-data.co.uk i skleja je w jeden plik.

Przykłady:
    python pobierz_football_data.py                      # główne ligi, sezony 2000/01 -> bieżący
    python pobierz_football_data.py --leagues E0 SP1     # tylko Premier League i La Liga
    python pobierz_football_data.py --start 2010 --extra POL
    python pobierz_football_data.py --refresh            # pobierz bieżący sezon jeszcze raz

Wymagania: pandas (opcjonalnie pyarrow -> zapis do .parquet, inaczej .csv.gz).

Surowe pliki trafiają do data/raw/<sezon>/<liga>.csv i nie są pobierane ponownie
(poza bieżącym sezonem z flagą --refresh), więc kolejne uruchomienia są szybkie
i nie obciążają serwera.
"""

from __future__ import annotations

import argparse
import io
import sys
import time
import urllib.error
import urllib.request
from datetime import date
from pathlib import Path

import pandas as pd

BASE = "https://www.football-data.co.uk"
USER_AGENT = "football-data-research-script/1.0 (personal statistics project)"

# Główne ligi (format "mmz4281/<sezon>/<kod>.csv")
MAIN_LEAGUES = {
    "E0": "Anglia - Premier League",
    "E1": "Anglia - Championship",
    "E2": "Anglia - League One",
    "E3": "Anglia - League Two",
    "EC": "Anglia - National League",
    "SC0": "Szkocja - Premiership",
    "SC1": "Szkocja - Championship",
    "SC2": "Szkocja - League One",
    "SC3": "Szkocja - League Two",
    "D1": "Niemcy - Bundesliga",
    "D2": "Niemcy - 2. Bundesliga",
    "I1": "Włochy - Serie A",
    "I2": "Włochy - Serie B",
    "SP1": "Hiszpania - La Liga",
    "SP2": "Hiszpania - Segunda",
    "F1": "Francja - Ligue 1",
    "F2": "Francja - Ligue 2",
    "N1": "Holandia - Eredivisie",
    "B1": "Belgia - Pro League",
    "P1": "Portugalia - Liga Portugal",
    "T1": "Turcja - Süper Lig",
    "G1": "Grecja - Super League",
}

# "Extra leagues" - jeden plik ze wszystkimi sezonami, mniej kolumn
# (zwykle tylko Pinnacle + średnia/maks. rynku). Format "new/<kod>.csv".
EXTRA_LEAGUES = {
    "POL": "Polska - Ekstraklasa",
    "AUT": "Austria", "SWZ": "Szwajcaria", "DNK": "Dania", "NOR": "Norwegia",
    "SWE": "Szwecja", "FIN": "Finlandia", "IRL": "Irlandia", "ROU": "Rumunia",
    "RUS": "Rosja", "ARG": "Argentyna", "BRA": "Brazylia", "MEX": "Meksyk",
    "USA": "USA - MLS", "CHN": "Chiny", "JPN": "Japonia",
}


# --------------------------------------------------------------------------- #
# Sezony
# --------------------------------------------------------------------------- #
def current_season_start(today: date | None = None) -> int:
    """Rok startu bieżącego sezonu (sezon zaczyna się ok. lipca/sierpnia)."""
    today = today or date.today()
    return today.year if today.month >= 7 else today.year - 1


def season_code(start_year: int) -> str:
    """2023 -> '2324', 1999 -> '9900'."""
    return f"{start_year % 100:02d}{(start_year + 1) % 100:02d}"


def season_label(start_year: int) -> str:
    """2023 -> '2023/24'."""
    return f"{start_year}/{(start_year + 1) % 100:02d}"


# --------------------------------------------------------------------------- #
# Pobieranie
# --------------------------------------------------------------------------- #
def fetch(url: str, retries: int = 3, timeout: int = 30) -> bytes | None:
    """Zwraca bajty pliku albo None, jeśli go nie ma (404)."""
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    for attempt in range(1, retries + 1):
        try:
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                return resp.read()
        except urllib.error.HTTPError as e:
            if e.code == 404:
                return None
            err = f"HTTP {e.code}"
        except (urllib.error.URLError, TimeoutError, ConnectionError) as e:
            err = str(e)
        if attempt < retries:
            wait = 2 ** attempt
            print(f"    ! {err}, ponawiam za {wait}s ({attempt}/{retries})")
            time.sleep(wait)
    print(f"    ! nie udało się pobrać {url}: {err}")
    return None


def download(url: str, dest: Path, force: bool, delay: float) -> str:
    """Pobiera plik do cache. Zwraca status: 'cache' | 'ok' | 'brak' | 'błąd'."""
    if dest.exists() and dest.stat().st_size > 0 and not force:
        return "cache"
    data = fetch(url)
    time.sleep(delay)  # grzecznie wobec serwera
    if data is None:
        return "brak"
    # Czasem zamiast CSV przychodzi strona HTML (np. brak pliku) - odrzuć
    if data[:200].lstrip().lower().startswith((b"<!doctype", b"<html")):
        return "brak"
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(data)
    return "ok"


# --------------------------------------------------------------------------- #
# Wczytywanie i czyszczenie
# --------------------------------------------------------------------------- #
# Do ok. sezonu 2018/19 średnie i maksima rynku pochodziły z BetBrain (Bb...),
# później z innego agregatora (Avg.../Max...). Ujednolicamy na nowe nazwy,
# żeby jedna kolumna (np. AvgH) obejmowała wszystkie sezony.
# Bb1X2, BbOU i BbAH (liczba bukmacherów w agregacie) zostają bez zmian.
BB_TO_NEW = {
    "BbAvH": "AvgH", "BbAvD": "AvgD", "BbAvA": "AvgA",
    "BbMxH": "MaxH", "BbMxD": "MaxD", "BbMxA": "MaxA",
    "BbAv>2.5": "Avg>2.5", "BbAv<2.5": "Avg<2.5",
    "BbMx>2.5": "Max>2.5", "BbMx<2.5": "Max<2.5",
    "BbAHh": "AHh",
    "BbAvAHH": "AvgAHH", "BbAvAHA": "AvgAHA",
    "BbMxAHH": "MaxAHH", "BbMxAHA": "MaxAHA",
}


def unify_market_columns(df: pd.DataFrame) -> pd.DataFrame:
    for old, new in BB_TO_NEW.items():
        if old not in df.columns:
            continue
        if new in df.columns:  # oba warianty w jednym pliku: uzupełnij braki
            df[new] = df[new].fillna(df[old])
            df = df.drop(columns=old)
        else:
            df = df.rename(columns={old: new})
    return df


def read_csv_robust(path: Path) -> pd.DataFrame:
    """
    Pliki football-data mają kilka znanych problemów: kodowanie latin-1/cp1252,
    BOM, puste wiersze na końcu, nadmiarowe przecinki w starych sezonach.
    """
    raw = path.read_bytes()
    for enc in ("utf-8-sig", "cp1252", "latin-1"):
        try:
            text = raw.decode(enc)
            break
        except UnicodeDecodeError:
            continue
    df = pd.read_csv(io.StringIO(text), on_bad_lines="skip", engine="python")
    # usuń kolumny "Unnamed: 57" itp. powstałe z przecinków na końcu wierszy
    df = df.loc[:, ~df.columns.astype(str).str.startswith("Unnamed")]
    df.columns = df.columns.str.strip()
    return df


def clean(df: pd.DataFrame) -> pd.DataFrame:
    # ujednolicenie nazw (extra leagues używają Home/Away/HG/AG/Res,
    # stare pliki greckiej ligi HT/AT)
    df = df.rename(columns={"Home": "HomeTeam", "Away": "AwayTeam",
                            "HT": "HomeTeam", "AT": "AwayTeam",
                            "HG": "FTHG", "AG": "FTAG", "Res": "FTR"})

    # wiersze bez drużyn = puste linie na końcu pliku
    df = df.dropna(subset=[c for c in ("HomeTeam", "AwayTeam") if c in df.columns],
                   how="any")
    df = unify_market_columns(df)

    # daty bywają w formacie dd/mm/yy i dd/mm/yyyy
    if "Date" in df.columns:
        d = df["Date"].astype(str).str.strip()
        parsed = pd.to_datetime(d, format="%d/%m/%Y", errors="coerce")
        short = parsed.isna()
        parsed[short] = pd.to_datetime(d[short], format="%d/%m/%y", errors="coerce")
        df["Date"] = parsed
    return df


# --------------------------------------------------------------------------- #
# Główna logika
# --------------------------------------------------------------------------- #
def main() -> int:
    cur = current_season_start()
    p = argparse.ArgumentParser(description="Pobieranie danych z football-data.co.uk")
    p.add_argument("--leagues", nargs="*", default=list(MAIN_LEAGUES),
                   help="kody głównych lig (domyślnie wszystkie), np. E0 SP1 D1")
    p.add_argument("--extra", nargs="*", default=[],
                   help="kody 'extra leagues', np. POL AUT; 'all' = wszystkie")
    p.add_argument("--start", type=int, default=2000, help="rok startu pierwszego sezonu")
    p.add_argument("--end", type=int, default=cur, help="rok startu ostatniego sezonu")
    p.add_argument("--out", type=Path, default=Path("data"), help="katalog wyjściowy")
    p.add_argument("--refresh", action="store_true",
                   help="pobierz ponownie bieżący sezon (trwa, więc plik się zmienia)")
    p.add_argument("--delay", type=float, default=1.0, help="przerwa między żądaniami [s]")
    p.add_argument("--no-combine", action="store_true", help="tylko pobierz, nie sklejaj")
    args = p.parse_args()

    unknown = [lg for lg in args.leagues if lg not in MAIN_LEAGUES]
    if unknown:
        print(f"Nieznane kody lig: {unknown}. Dostępne: {', '.join(MAIN_LEAGUES)}")
        return 1
    extra = list(EXTRA_LEAGUES) if args.extra == ["all"] else args.extra
    unknown = [lg for lg in extra if lg not in EXTRA_LEAGUES]
    if unknown:
        print(f"Nieznane extra leagues: {unknown}. Dostępne: {', '.join(EXTRA_LEAGUES)}")
        return 1

    raw_dir = args.out / "raw"
    stats = {"ok": 0, "cache": 0, "brak": 0}
    frames: list[pd.DataFrame] = []

    # --- główne ligi, plik na sezon ---
    for year in range(args.start, args.end + 1):
        code = season_code(year)
        print(f"Sezon {season_label(year)}")
        for lg in args.leagues:
            dest = raw_dir / code / f"{lg}.csv"
            url = f"{BASE}/mmz4281/{code}/{lg}.csv"
            force = args.refresh and year == cur
            status = download(url, dest, force, args.delay)
            stats[status if status in stats else "brak"] += 1
            if status == "brak":
                continue  # liga mogła nie istnieć w bazie w danym sezonie
            print(f"  {lg:4s} {status}")
            if not args.no_combine:
                try:
                    df = clean(read_csv_robust(dest))
                except Exception as e:  # pojedynczy zepsuty plik nie zatrzymuje całości
                    print(f"    ! nie udało się wczytać {dest}: {e}")
                    continue
                df["Div"] = lg
                df["Season"] = season_label(year)
                df["League"] = MAIN_LEAGUES[lg]
                frames.append(df)

    # --- extra leagues, jeden plik na ligę ---
    for lg in extra:
        dest = raw_dir / "extra" / f"{lg}.csv"
        status = download(f"{BASE}/new/{lg}.csv", dest, args.refresh, args.delay)
        stats[status if status in stats else "brak"] += 1
        print(f"Extra {lg:4s} {status}")
        if status != "brak" and not args.no_combine:
            df = clean(read_csv_robust(dest))
            df["Div"] = lg
            df["League"] = EXTRA_LEAGUES[lg]
            # Season w extra leagues jest już w pliku (np. '2023/2024' albo 2023)
            df["Season"] = df.get("Season", pd.Series(dtype=str)).astype(str)
            frames.append(df)

    print(f"\nPobrane: {stats['ok']}, z cache: {stats['cache']}, brak pliku: {stats['brak']}")

    if args.no_combine or not frames:
        return 0

    all_df = pd.concat(frames, ignore_index=True, sort=False)
    # kolumny identyfikujące na początek, reszta (kursy) za nimi
    front = [c for c in ["Div", "League", "Season", "Date", "Time", "HomeTeam",
                         "AwayTeam", "FTHG", "FTAG", "FTR"] if c in all_df.columns]
    all_df = all_df[front + [c for c in all_df.columns if c not in front]]

    # kolumny z kursami -> liczby (czasem są tam puste stringi)
    for c in all_df.columns[len(front):]:
        if all_df[c].dtype == object:
            conv = pd.to_numeric(all_df[c], errors="coerce")
            if conv.notna().sum() >= 0.5 * all_df[c].notna().sum():
                all_df[c] = conv

    try:
        out = args.out / "matches.parquet"
        all_df.to_parquet(out, index=False)
    except ImportError:
        out = args.out / "matches.csv.gz"
        all_df.to_csv(out, index=False)

    print(f"Zapisano {len(all_df):,} meczów, {all_df.shape[1]} kolumn -> {out}")
    # krótki raport pokrycia najważniejszych kursów
    for col in ["B365H", "PSH", "PSCH", "AvgH", "MaxH", "AvgCH"]:
        if col in all_df.columns:
            print(f"  {col:6s} dostępne w {all_df[col].notna().mean():6.1%} meczów")
    return 0


if __name__ == "__main__":
    sys.exit(main())