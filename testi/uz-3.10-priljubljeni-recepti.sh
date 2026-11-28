#!/usr/bin/env bash
# Avtomatsko preverjanje pogojev zadovoljstva UZ-3.10 Priljubljeni recepti (#33)
#
# Uporaba:
#   1. docker compose up -d          (baza)
#   2. cd PojejMe.Api && dotnet run  (API, privzeto http://localhost:5165)
#   3. v drugem terminalu: bash testi/uz-3.10-priljubljeni-recepti.sh [URL]
#
# Uporabnik A: zaseben recept Palacinke, javen recept Golaz, zaseben recept Skrivnost
# Uporabnik B: zaseben recept Smoothie
# A shrani Palacinke in Golaz, B shrani Golaz (javen recept od A) in Smoothie.

URL="${1:-http://localhost:5165}"
ADMIN_KLJUC="lokalni-admin-kljuc"
TMP="$(mktemp -d)"
USPELO=0
PADLO=0
CAS="$(date +%s)"

klic() {
  local args=(-s -o "$TMP/telo" -w "%{http_code}" -X "$1" "$URL$2")
  [ -n "$3" ] && args+=(-H "Content-Type: application/json" --data "$3")
  [ -n "$4" ] && args+=(-H "Authorization: Bearer $4")
  KODA=$(curl "${args[@]}")
  TELO=$(cat "$TMP/telo" 2>/dev/null)
}

preveri() {
  if [ "$KODA" = "$2" ]; then
    echo "  ✔ $1 (HTTP $KODA)"; USPELO=$((USPELO + 1))
  else
    echo "  ✘ $1 (pričakovano $2, dobljeno $KODA)"
    echo "    odgovor: $(echo "$TELO" | head -c 300)"
    PADLO=$((PADLO + 1))
  fi
}
ok()     { echo "  ✔ $1"; USPELO=$((USPELO + 1)); }
napaka() { echo "  ✘ $1"; [ -n "$2" ] && echo "    $2"; PADLO=$((PADLO + 1)); }
vsebuje() { if echo "$TELO" | grep -qF "$2"; then ok "$1"; else napaka "$1 (ni: $2)" "$(echo "$TELO" | head -c 400)"; fi; }

stevilka() { echo "$TELO" | grep -o "\"$1\":[0-9]*" | head -1 | sed 's/.*://'; }
besedilo() { echo "$TELO" | grep -o "\"$1\":\"[^\"]*\"" | head -1 | sed 's/^[^:]*:"//; s/"$//'; }

# preveri_zbirko OPIS ZETON PRICAKOVANO -> imena receptov v zbirki priljubljenih (v vrstnem redu odgovora)
preveri_zbirko() {
  klic GET /api/priljubljeni "" "$2"
  local z
  z="$(echo "$TELO" | grep -o '"ime":"PR [A-Za-z]* '"$CAS"'"' | sed 's/"ime":"PR //; s/ .*//' | tr '\n' ' ')"
  if [ "$KODA" = "200" ] && [ "$z" = "$3" ]; then
    ok "$1 → ${3:-(prazna)}"
  else
    napaka "$1: pričakovano '${3:-(prazna)}', dobljeno '$z' (HTTP $KODA)" "$(echo "$TELO" | head -c 300)"
  fi
}

echo "== UZ-3.10 Priljubljeni recepti — testiranje na $URL =="

klic GET /api/status
if [ "$KODA" != "200" ]; then
  echo "API ne teče na $URL. Najprej zaženi: docker compose up -d  in  cd PojejMe.Api && dotnet run"
  exit 1
fi

prijava() { # U
  klic POST /api/auth/prijava "{\"email\":\"pr-$1-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"
  besedilo zeton
}
for U in A B; do
  klic POST /api/auth/registracija "{\"ime\":\"Tester $U\",\"email\":\"pr-$U-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"
done
ZETON_A="$(prijava A)"; ZETON_B="$(prijava B)"
[ -n "$ZETON_A" ] && [ -n "$ZETON_B" ] || { echo "Prijava ni uspela: $TELO"; exit 1; }

KODA=$(curl -s -o "$TMP/telo" -w "%{http_code}" -X POST "$URL/api/zivila" \
  -H "Content-Type: application/json" -H "X-Admin-Kljuc: $ADMIN_KLJUC" \
  --data "{\"ime\":\"PR moka $CAS\",\"skupinaId\":3,\"energijaKcal\":364}")
TELO=$(cat "$TMP/telo"); MOKA="$(stevilka id)"
[ -n "$MOKA" ] || { echo "Testnega živila ni bilo mogoče dodati: $TELO"; exit 1; }

recept() { # IME JAVEN ZETON
  local json="{\"ime\":\"PR $1 $CAS\",\"javen\":$2,\"steviloPorcij\":2,\"sestavine\":[{\"ziviloId\":$MOKA,\"kolicina\":200,\"enota\":\"g\"}],\"koraki\":[\"Pripravi.\"]}"
  klic POST /api/recepti "$json" "$3"
  stevilka id
}
PALACINKE="$(recept Palacinke false "$ZETON_A")"
GOLAZ="$(recept Golaz true "$ZETON_A")"
SKRIVNOST="$(recept Skrivnost false "$ZETON_A")"
SMOOTHIE="$(recept Smoothie false "$ZETON_B")"
[ -n "$PALACINKE" ] && [ -n "$GOLAZ" ] && [ -n "$SKRIVNOST" ] && [ -n "$SMOOTHIE" ] || { echo "Recepti niso bili ustvarjeni: $TELO"; exit 1; }
echo "Priprava: uporabnika A in B, recepti Palacinke=$PALACINKE Golaz=$GOLAZ (javen) Skrivnost=$SKRIVNOST Smoothie=$SMOOTHIE"

echo
echo "1) Preveri z dodajanjem recepta med priljubljene"
klic POST "/api/priljubljeni/$PALACINKE" "" "$ZETON_A"; preveri "A shrani svoj recept Palacinke" 201
vsebuje "odgovor: shranjeno prvič" '"zeShranjen":false'
klic POST "/api/priljubljeni/$GOLAZ" "" "$ZETON_A";     preveri "A shrani svoj javni recept Golaz" 201
klic POST "/api/priljubljeni/$GOLAZ" "" "$ZETON_B";     preveri "B shrani javni recept Golaz od A" 201
klic POST "/api/priljubljeni/$SMOOTHIE" "" "$ZETON_B";  preveri "B shrani svoj recept Smoothie" 201

echo "3) Preveri z ločeno osebno zbirko priljubljenih receptov za vsakega uporabnika"
preveri_zbirko "zbirka A (najnovejši najprej)" "$ZETON_A" "Golaz Palacinke "
preveri_zbirko "zbirka B (najnovejši najprej)" "$ZETON_B" "Smoothie Golaz "
klic POST "/api/priljubljeni/$SKRIVNOST" "" "$ZETON_B"
preveri "B ne more shraniti zasebnega recepta od A" 404

echo "5) Preveri, da isti recept ni večkrat shranjen med priljubljene"
klic POST "/api/priljubljeni/$PALACINKE" "" "$ZETON_A"
preveri "A ponovno shrani Palacinke" 200
vsebuje "odgovor: recept je že shranjen" '"zeShranjen":true'
preveri_zbirko "Palacinke so v zbirki A samo enkrat" "$ZETON_A" "Golaz Palacinke "

echo "2) Preveri z odstranjevanjem recepta iz priljubljenih"
klic DELETE "/api/priljubljeni/$PALACINKE" "" "$ZETON_A"
preveri "A odstrani Palacinke" 204
preveri_zbirko "zbirka A brez Palacink" "$ZETON_A" "Golaz "
preveri_zbirko "zbirka B ostane nespremenjena" "$ZETON_B" "Smoothie Golaz "
klic DELETE "/api/priljubljeni/$PALACINKE" "" "$ZETON_A"
preveri "ponovno odstranjevanje (ni več v zbirki)" 404
klic DELETE "/api/priljubljeni/$SMOOTHIE" "" "$ZETON_A"
preveri "A ne more odstraniti recepta iz zbirke B" 404
preveri_zbirko "zbirka B še vedno vsebuje Smoothie" "$ZETON_B" "Smoothie Golaz "

echo "4) Preveri s ponovnim dostopom do shranjenih receptov"
ZETON_A2="$(prijava A)"
preveri_zbirko "po ponovni prijavi ima A še vedno Golaz" "$ZETON_A2" "Golaz "
vsebuje "shranjen recept vsebuje sestavine in korake" '"koraki":["Pripravi."]'
klic GET "/api/recepti/$GOLAZ" "" "$ZETON_B"
preveri "B odpre shranjen recept Golaz" 200

echo "6) Dodatno"
J="{\"ime\":\"PR Golaz $CAS\",\"javen\":false,\"steviloPorcij\":2,\"sestavine\":[{\"ziviloId\":$MOKA,\"kolicina\":200,\"enota\":\"g\"}],\"koraki\":[\"Pripravi.\"]}"
klic PUT "/api/recepti/$GOLAZ" "$J" "$ZETON_A"; preveri "A spremeni Golaz v zasebnega" 200
preveri_zbirko "B ne vidi več zasebnega recepta v zbirki" "$ZETON_B" "Smoothie "
preveri_zbirko "A ima Golaz še vedno (svoj recept)" "$ZETON_A" "Golaz "
klic POST "/api/priljubljeni/999999" "" "$ZETON_A"
preveri "neobstoječ recept" 404
klic GET /api/priljubljeni
preveri "brez prijave ni dostopa" 401

rm -rf "$TMP"
echo
echo "== Rezultat: $USPELO uspešnih, $PADLO neuspešnih =="
[ "$PADLO" = "0" ]
