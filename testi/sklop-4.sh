#!/usr/bin/env bash
# Avtomatsko preverjanje sklopa 4 (UZ-4.1 – UZ-4.10): načrtovanje, skupno življenje in stroški
#
# Uporaba:
#   1. docker compose up -d          (baza)
#   2. cd PojejMe.Api && dotnet run  (API, privzeto http://localhost:5165)
#   3. v drugem terminalu: bash testi/sklop-4.sh [URL]
#
# Uporabnika A in B sta v istem gospodinjstvu, C je v drugem gospodinjstvu.

URL="${1:-http://localhost:5165}"
ADMIN_KLJUC="lokalni-admin-kljuc"
TMP="$(mktemp -d)"
USPELO=0
PADLO=0
CAS="$(date +%s)"

klic() { # METODA POT [TELO] [ZETON]
  local args=(-s -o "$TMP/telo" -D "$TMP/glave" -w "%{http_code}" -X "$1" "$URL$2")
  [ -n "$3" ] && args+=(-H "Content-Type: application/json" --data "$3")
  [ -n "$4" ] && args+=(-H "Authorization: Bearer $4")
  KODA=$(curl "${args[@]}")
  TELO=$(cat "$TMP/telo" 2>/dev/null)
}
admin() { # METODA POT TELO
  KODA=$(curl -s -o "$TMP/telo" -w "%{http_code}" -X "$1" "$URL$2" \
    -H "Content-Type: application/json" -H "X-Admin-Kljuc: $ADMIN_KLJUC" --data "$3")
  TELO=$(cat "$TMP/telo")
}

preveri() {
  if [ "$KODA" = "$2" ]; then
    echo "  ✔ $1 (HTTP $KODA)"; USPELO=$((USPELO + 1))
  else
    echo "  ✘ $1 (pričakovano $2, dobljeno $KODA)"
    echo "    odgovor: $(echo "$TELO" | head -c 400)"
    PADLO=$((PADLO + 1))
  fi
}
ok()     { echo "  ✔ $1"; USPELO=$((USPELO + 1)); }
napaka() { echo "  ✘ $1"; [ -n "$2" ] && echo "    $2"; PADLO=$((PADLO + 1)); }
vsebuje() { if echo "$TELO" | grep -qF -- "$2"; then ok "$1"; else napaka "$1 (ni: $2)" "$(echo "$TELO" | head -c 400)"; fi; }
ne_vsebuje() { if echo "$TELO" | grep -qF -- "$2"; then napaka "$1 (je: $2)" "$(echo "$TELO" | head -c 400)"; else ok "$1"; fi; }

stevilka() { echo "$TELO" | grep -o "\"$1\":[0-9.-]*" | head -1 | sed 's/.*://'; }
besedilo() { echo "$TELO" | grep -o "\"$1\":\"[^\"]*\"" | head -1 | sed 's/^[^:]*:"//; s/"$//'; }

# datum + N dni (GNU date ali BSD date na macOS)
datum() { date -d "+$1 day" +%Y-%m-%d 2>/dev/null || date -v+"$1"d +%Y-%m-%d; }

echo "== Sklop 4 — testiranje na $URL =="

klic GET /api/status
if [ "$KODA" != "200" ]; then
  echo "API ne teče na $URL. Najprej zaženi: docker compose up -d  in  cd PojejMe.Api && dotnet run"
  exit 1
fi

# ---------- priprava: uporabniki, gospodinjstvo, živila, recepti ----------
for U in A B C; do
  klic POST /api/auth/registracija "{\"ime\":\"S4 $U\",\"email\":\"s4-$U-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"
done
prijava() { klic POST /api/auth/prijava "{\"email\":\"s4-$1-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"; besedilo zeton; }
ZA="$(prijava A)"; ZB="$(prijava B)"; ZC="$(prijava C)"
[ -n "$ZA" ] && [ -n "$ZB" ] && [ -n "$ZC" ] || { echo "Prijava ni uspela: $TELO"; exit 1; }
klic GET /api/auth/jaz "" "$ZA"; ID_A="$(stevilka id)"
klic GET /api/auth/jaz "" "$ZB"; ID_B="$(stevilka id)"

klic POST /api/gospodinjstvo/koda "" "$ZA"; KODA_G="$(besedilo koda)"
klic POST /api/gospodinjstvo/pridruzi "{\"koda\":\"$KODA_G\"}" "$ZB"
preveri "B se pridruži gospodinjstvu A" 200

zivilo() { # IME TELO -> id
  admin POST /api/zivila "{\"ime\":\"$1 $CAS\",\"skupinaId\":$2$3}"
  stevilka id
}
MOKA="$(zivilo "S4 moka" 3 ',"cenaNaKg":1.20')"
MLEKO="$(zivilo "S4 mleko" 5 ',"alergenIds":[7],"cenaNaKg":1.00')"
OVSENI="$(zivilo "S4 ovseni napitek" 12 ',"cenaNaKg":0.40')"
JAJCE="$(zivilo "S4 jajce" 8 ',"cenaNaKos":0.30')"
JABOLKA="$(zivilo "Jabolka s4" 1)"
BUCKE="$(zivilo "S4 bučke" 2 ',"sezonaOd":6,"sezonaDo":9')"
[ -n "$MOKA" ] && [ -n "$BUCKE" ] || { echo "Živil ni bilo mogoče dodati: $TELO"; exit 1; }

admin POST /api/zivila "{\"ime\":\"S4 napaka $CAS\",\"skupinaId\":2,\"sezonaOd\":6}"
preveri "Sezona brez konca (400)" 400

recept() { # IME JAVEN ZETON SESTAVINE PORCIJE
  klic POST /api/recepti "{\"ime\":\"$1 $CAS\",\"steviloPorcij\":$5,\"javen\":$2,\"sestavine\":[$4],\"koraki\":[\"Pripravi.\"]}" "$3"
  stevilka id
}
PALACINKE="$(recept "S4 Palačinke" true "$ZA" "{\"ziviloId\":$MOKA,\"kolicina\":250,\"enota\":\"g\"},{\"ziviloId\":$MLEKO,\"kolicina\":500,\"enota\":\"ml\"},{\"ziviloId\":$JAJCE,\"kolicina\":2,\"enota\":\"kos\"}" 2)"
PITA="$(recept "S4 Jabolčna pita" false "$ZA" "{\"ziviloId\":$MOKA,\"kolicina\":200,\"enota\":\"g\"},{\"ziviloId\":$JABOLKA,\"kolicina\":500,\"enota\":\"g\"}" 4)"
KASA="$(recept "S4 Kaša" false "$ZB" "{\"ziviloId\":$OVSENI,\"kolicina\":300,\"enota\":\"ml\"},{\"ziviloId\":$MOKA,\"kolicina\":50,\"enota\":\"g\"}" 1)"

# ---------- UZ-4.3 Osebna živila (+ UZ-4.4 cena ob vnosu) ----------
echo "-- UZ-4.3 Osebna živila"
klic POST /api/shramba "{\"ziviloId\":$MOKA,\"kolicina\":1,\"enota\":\"kg\",\"lokacija\":\"Shramba\",\"cena\":1.50}" "$ZA"
preveri "Dodaj moko s ceno" 201; Z_MOKA="$(stevilka id)"
klic POST /api/shramba "{\"ziviloId\":$MLEKO,\"kolicina\":1,\"enota\":\"l\",\"lokacija\":\"Hladilnik\",\"osebno\":true,\"cena\":1.20}" "$ZA"
preveri "Dodaj osebno mleko" 201; Z_MLEKO="$(stevilka id)"
vsebuje "Mleko je osebno" '"osebno":true'
klic POST /api/shramba "{\"ziviloId\":$JAJCE,\"kolicina\":6,\"enota\":\"kos\",\"lokacija\":\"Hladilnik\"}" "$ZA"
Z_JAJCE="$(stevilka id)"

klic POST "/api/shramba/$Z_MLEKO/poraba" '{"kolicina":0.1}' "$ZB"
preveri "B ne more porabiti osebnega mleka A (403)" 403
klic PUT "/api/shramba/$Z_MOKA/osebno" "" "$ZB"
preveri "B ne more prilastiti moke, ki jo je dodal A (403)" 403
klic POST "/api/shramba/$Z_MLEKO/sprosti" "" "$ZB"
preveri "B ne more sprostiti tujega osebnega živila (403)" 403
klic POST "/api/shramba/$Z_MLEKO/sprosti" "" "$ZA"
preveri "A sprosti mleko" 200
vsebuje "Mleko je zdaj skupno" '"osebno":false'
klic PUT "/api/shramba/$Z_MLEKO/osebno" "" "$ZA"
preveri "A mleko spet označi kot osebno" 200
klic GET "/api/recepti/$KASA/manjkajoce" "" "$ZB"
preveri "Recepti B ne upoštevajo osebnih živil A" 200

# ---------- UZ-4.1 Tedenski jedilnik ----------
echo "-- UZ-4.1 Tedenski jedilnik"
# naslednji ponedeljek (teden v prihodnosti, da veljajo tudi opomniki in zamenjave)
for i in 1 2 3 4 5 6 7; do
  D="$(datum $i)"
  if [ "$(date -d "$D" +%u 2>/dev/null || date -j -f %Y-%m-%d "$D" +%u)" = "1" ]; then PON="$D"; break; fi
done
TOR="$(date -d "$PON +1 day" +%Y-%m-%d 2>/dev/null || date -j -v+1d -f %Y-%m-%d "$PON" +%Y-%m-%d)"
NASL="$(date -d "$PON +7 day" +%Y-%m-%d 2>/dev/null || date -j -v+7d -f %Y-%m-%d "$PON" +%Y-%m-%d)"

klic POST /api/jedilnik "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\",\"receptId\":$PALACINKE}" "$ZA"
preveri "A doda palačinke za ponedeljkovo kosilo" 201; O1="$(stevilka id)"
klic POST /api/jedilnik "{\"datum\":\"$TOR\",\"obrok\":\"Vecerja\",\"receptId\":$PITA,\"steviloPorcij\":3}" "$ZB"
preveri "B doda zaseben recept člana gospodinjstva" 201
klic POST /api/jedilnik "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\",\"receptId\":$PITA}" "$ZC"
preveri "C ne vidi zasebnega recepta A (400)" 400
klic POST /api/jedilnik "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\"}" "$ZA"
preveri "Obrok brez recepta (400)" 400
klic GET "/api/jedilnik?teden=$TOR" "" "$ZB"
preveri "Jedilnik tedna" 200
vsebuje "Teden se začne s ponedeljkom" "\"od\":\"$PON\""
vsebuje "Dva obroka" '"steviloObrokov":2'
klic GET "/api/jedilnik?teden=$PON" "" "$ZC"
vsebuje "Drugo gospodinjstvo ima prazen jedilnik" '"steviloObrokov":0'
klic PUT "/api/jedilnik/$O1" "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\",\"receptId\":$PALACINKE,\"steviloPorcij\":4,\"opomba\":\"dvojna mera\"}" "$ZA"
preveri "Uredi obrok (4 porcije)" 200
vsebuje "Porcije posodobljene" '"steviloPorcij":4'
klic POST /api/jedilnik/kopiraj "{\"izTedna\":\"$PON\",\"vTeden\":\"$NASL\"}" "$ZA"
preveri "Kopiraj teden" 200
vsebuje "Kopirana 2 obroka" '"kopirano":2'
klic POST /api/jedilnik/kopiraj "{\"izTedna\":\"$PON\",\"vTeden\":\"$NASL\"}" "$ZA"
vsebuje "Ponovno kopiranje ne podvaja" '"preskoceno":2'
klic POST /api/jedilnik/kopiraj "{\"izTedna\":\"$PON\",\"vTeden\":\"$TOR\"}" "$ZA"
preveri "Kopiranje v isti teden (400)" 400

# ---------- UZ-4.2 Razpored kuhanja ----------
echo "-- UZ-4.2 Razpored kuhanja"
klic POST /api/kuhanje/samodejno "{\"teden\":\"$PON\"}" "$ZA"
preveri "Samodejni razpored" 200
vsebuje "Dodeljena 2 termina" 'Dodeljenih terminov: 2'
klic POST /api/kuhanje "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\",\"kuharId\":$ID_A}" "$ZA"
preveri "Ponedeljkovo kosilo kuha A (prerazporeditev)" 200; D1="$(stevilka id)"
klic POST /api/kuhanje "{\"datum\":\"$PON\",\"obrok\":\"Kosilo\",\"kuharId\":999999}" "$ZA"
preveri "Kuhar izven gospodinjstva (400)" 400
klic GET "/api/kuhanje/opomniki?dni=14" "" "$ZA"
preveri "Opomniki za A" 200
vsebuje "Opomnik vsebuje palačinke" "S4 Palačinke $CAS"
klic POST "/api/kuhanje/$D1/zamenjava" "{\"prejemnikId\":$ID_B,\"sporocilo\":\"Imam izpit\"}" "$ZB"
preveri "B ne more predlagati zamenjave za kuhanje A (403)" 403
klic POST "/api/kuhanje/$D1/zamenjava" "{\"prejemnikId\":$ID_B,\"sporocilo\":\"Imam izpit\"}" "$ZA"
preveri "A predlaga zamenjavo B" 201; ZAM="$(stevilka id)"
klic POST "/api/kuhanje/$D1/zamenjava" "{\"prejemnikId\":$ID_B}" "$ZA"
preveri "Druga prošnja za isti termin (409)" 409
klic GET "/api/kuhanje/opomniki?dni=14" "" "$ZB"
vsebuje "B vidi čakajočo prošnjo" '"stanje":"Caka"'
klic POST "/api/kuhanje/zamenjave/$ZAM/sprejmi" "" "$ZB"
preveri "B sprejme zamenjavo" 200
vsebuje "Zamenjava sprejeta" '"stanje":"Sprejeta"'
klic GET "/api/kuhanje/$D1" "" "$ZA"
vsebuje "Kosilo zdaj kuha B" "\"kuharId\":$ID_B"
klic POST "/api/kuhanje/zamenjave/$ZAM/zavrni" "" "$ZB"
preveri "Zaključene prošnje ni mogoče zavrniti (409)" 409

# ---------- UZ-4.4 Delitev stroškov ----------
echo "-- UZ-4.4 Delitev stroškov"
klic POST /api/stroski '{"opis":"Tedenski nakup","cena":10.00}' "$ZB"
preveri "B zabeleži skupen nakup" 201
klic POST /api/stroski '{"cena":5}' "$ZB"
preveri "Nakup brez opisa in živila (400)" 400
klic GET /api/stroski "" "$ZA"
vsebuje "Seznam vsebuje nakup moke iz shrambe" "S4 moka $CAS"
klic GET /api/stroski/mesecno "" "$ZA"
preveri "Mesečni pregled" 200
vsebuje "Skupaj 12,70 EUR" '"skupaj":12.7'
vsebuje "Skupni stroški 11,50 EUR (osebno mleko ni vključeno)" '"skupniStroski":11.5'
vsebuje "A nakaže B 4,25 EUR" "\"odId\":$ID_A,\"od\":\"S4 A\",\"komuId\":$ID_B,\"komu\":\"S4 B\",\"znesek\":4.25"
klic GET "/api/stroski/mesecno?mesec=2026-13" "" "$ZA"
preveri "Neveljaven mesec (400)" 400

# ---------- UZ-4.6 Nadomestki sestavin ----------
echo "-- UZ-4.6 Nadomestki sestavin"
admin POST "/api/zivila/$MLEKO/nadomestki" "{\"nadomestekId\":$OVSENI,\"razmerje\":1,\"opomba\":\"brez laktoze\"}"
preveri "Admin doda nadomestek mleko -> ovseni napitek" 201
admin POST "/api/zivila/$MLEKO/nadomestki" "{\"nadomestekId\":$OVSENI}"
preveri "Podvojen nadomestek (409)" 409
klic PUT /api/profil "{\"prehranskeOmejitveIds\":[],\"alergenIds\":[7]}" "$ZA"
klic GET "/api/recepti/$PALACINKE/nadomestki" "" "$ZA"
preveri "Nadomestki za palačinke" 200
vsebuje "Mleko vsebuje alergen" 'vsebuje alergen: Mleko'
vsebuje "Predlagan ovseni napitek" "S4 ovseni napitek $CAS"

# ---------- UZ-4.5 Proračun ----------
echo "-- UZ-4.5 Prilagoditev receptov proračunu"
klic GET "/api/recepti/$PITA/cena" "" "$ZA"
preveri "Cena pite" 200
vsebuje "Jabolka nimajo cene" "\"brezCene\":[\"Jabolka s4 $CAS\"]"
klic GET "/api/recepti/proracun?znesek=5" "" "$ZB"
preveri "Recepti do 5 EUR" 200
vsebuje "Palačinke so v proračunu" "S4 Palačinke $CAS"
klic GET "/api/recepti/$PALACINKE/cenejse" "" "$ZB"
preveri "Cenejše alternative za palačinke (B)" 200
vsebuje "Mleko B mora kupiti po ceni iz nakupa (osebno živilo A)" '"zaNakup":0.60'
vsebuje "Cenejši nadomestek: ovseni napitek" "\"nadomestek\":\"S4 ovseni napitek $CAS\""
klic GET "/api/recepti/proracun?znesek=-1" "" "$ZA"
preveri "Negativen znesek (400)" 400

# ---------- UZ-4.7 Sezonska živila ----------
echo "-- UZ-4.7 Sezonska živila"
klic GET "/api/sezonska-zivila?mesec=7" "" "$ZA"
preveri "Sezonsko v juliju" 200
vsebuje "Bučke (sezona živila)" "S4 bučke $CAS"
ne_vsebuje "Jabolka v juliju niso v sezoni" "Jabolka s4 $CAS"
klic GET "/api/sezonska-zivila?mesec=11" "" "$ZA"
vsebuje "Jabolka v novembru (sezonski koledar)" "Jabolka s4 $CAS"
vsebuje "Predlagana jabolčna pita" "S4 Jabolčna pita $CAS"
klic GET "/api/sezonska-zivila?mesec=13" "" "$ZA"
preveri "Neveljaven mesec (400)" 400

# ---------- UZ-4.8 Deljenje viškov ----------
echo "-- UZ-4.8 Deljenje viškov"
klic POST /api/viski "{\"zalogaId\":$Z_JAJCE,\"kolicina\":3,\"opis\":\"Sveža jajca\",\"krajPrevzema\":\"Ljubljana\"}" "$ZA"
preveri "A objavi 3 jajca" 201; V1="$(stevilka id)"
klic POST /api/viski "{\"zalogaId\":$Z_JAJCE,\"kolicina\":4}" "$ZA"
preveri "Več, kot je prostega (400)" 400
klic POST /api/viski "{\"zalogaId\":$Z_MLEKO}" "$ZB"
preveri "B ne more deliti osebnega mleka A (403)" 403
klic GET /api/viski "" "$ZC"
vsebuje "C vidi višek" "S4 jajce $CAS"
klic POST "/api/viski/$V1/rezerviraj" "" "$ZB"
preveri "Svojega gospodinjstva ni mogoče rezervirati (400)" 400
klic POST "/api/viski/$V1/rezerviraj" "" "$ZC"
preveri "C rezervira" 200
klic POST "/api/viski/$V1/rezerviraj" "" "$ZC"
preveri "Ponovna rezervacija (409)" 409
klic POST "/api/viski/$V1/prevzeto" "" "$ZA"
preveri "A potrdi prevzem" 200
klic GET /api/shramba "" "$ZC"
vsebuje "Jajca so v shrambi C" "S4 jajce $CAS"
klic GET "/api/shramba/$Z_JAJCE" "" "$ZA"
vsebuje "A ima še 3 jajca" '"kolicina":3'
klic GET "/api/shramba/dogodki?vrsta=Podarjeno" "" "$ZA"
vsebuje "Dogodek Podarjeno" '"vrsta":"Podarjeno"'

# ---------- UZ-4.9 Točke, nizi in značke ----------
echo "-- UZ-4.9 Priljubljeni recepti in dosežki"
klic POST "/api/priljubljeni/$PALACINKE" "" "$ZB"
klic POST "/api/priljubljeni/$PALACINKE" "" "$ZA"
klic GET /api/priljubljeni/gospodinjstvo "" "$ZA"
preveri "Priljubljeni v gospodinjstvu" 200
vsebuje "Palačinke ima rada 2 člana" '"steviloClanov":2'
klic GET /api/dosezki "" "$ZA"
preveri "Dosežki A" 200
vsebuje "Značka Dobrotnik" '"koda":"dobrotnik","ime":"Dobrotnik","opis":"Podari prvi višek hrane.","pridobljena":true'
vsebuje "Lestvica gospodinjstva" '"lestvica":[{"mesto":1'
klic GET /api/dosezki "" "$ZC"
vsebuje "C ima prevzet višek" '"opis":"Prevzeti viški","stevilo":1'

# ---------- UZ-4.10 Izvoz jedilnika ----------
echo "-- UZ-4.10 Izvoz jedilnika"
klic GET "/api/jedilnik/izvoz.pdf?teden=$PON" "" "$ZA"
preveri "Izvoz PDF" 200
if head -c 5 "$TMP/telo" | grep -q '%PDF-'; then ok "Datoteka je PDF"; else napaka "Datoteka ni PDF"; fi
if grep -qi "content-type: application/pdf" "$TMP/glave"; then ok "Content-Type application/pdf"; else napaka "Napačen Content-Type"; fi
klic GET "/api/jedilnik/izvoz.ics?teden=$PON" "" "$ZB"
preveri "Izvoz ICS" 200
vsebuje "Koledar" 'BEGIN:VCALENDAR'
vsebuje "Dogodek kosila" 'SUMMARY:Kosilo:'
vsebuje "Opomnik za kuharja B" 'BEGIN:VALARM'

rm -rf "$TMP"
echo
echo "== Rezultat: uspelo $USPELO, padlo $PADLO =="
[ "$PADLO" -eq 0 ]
