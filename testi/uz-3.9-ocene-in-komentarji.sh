#!/usr/bin/env bash
# Avtomatsko preverjanje pogojev zadovoljstva UZ-3.9 Ocene in komentarji (#32)
#
# Uporaba:
#   1. docker compose up -d          (baza)
#   2. cd PojejMe.Api && dotnet run  (API, privzeto http://localhost:5165)
#   3. v drugem terminalu: bash testi/uz-3.9-ocene-in-komentarji.sh [URL]
#
# Uporabnik A objavi javen recept Palacinke in zaseben recept Skrivnost.
# Uporabnika B in C ocenjujeta in komentirata javni recept:
#   B: ocena 5;  C: ocena 4 + komentar "Dobro, malo presladko";  B: komentar brez ocene
#   povprečje = (5 + 4) / 2 = 4.5; ko B ponovno oceni s 3, šteje njegova zadnja ocena: (3 + 4) / 2 = 3.5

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
vsebuje() { if echo "$TELO" | grep -qF "$2"; then ok "$1"; else napaka "$1 (ni: $2)" "$(echo "$TELO" | head -c 500)"; fi; }

stevilka() { echo "$TELO" | grep -o "\"$1\":[0-9]*" | head -1 | sed 's/.*://'; }
besedilo() { echo "$TELO" | grep -o "\"$1\":\"[^\"]*\"" | head -1 | sed 's/^[^:]*:"//; s/"$//'; }

echo "== UZ-3.9 Ocene in komentarji — testiranje na $URL =="

klic GET /api/status
if [ "$KODA" != "200" ]; then
  echo "API ne teče na $URL. Najprej zaženi: docker compose up -d  in  cd PojejMe.Api && dotnet run"
  exit 1
fi

for U in A B C; do
  klic POST /api/auth/registracija "{\"ime\":\"Tester $U\",\"email\":\"ok-$U-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"
  klic POST /api/auth/prijava "{\"email\":\"ok-$U-$CAS@pojej.me\",\"geslo\":\"TestGeslo123!\"}"
  Z="$(besedilo zeton)"
  [ -n "$Z" ] || { echo "Prijava uporabnika $U ni uspela ($KODA): $TELO"; exit 1; }
  eval "ZETON_$U=\"\$Z\""
done

KODA=$(curl -s -o "$TMP/telo" -w "%{http_code}" -X POST "$URL/api/zivila" \
  -H "Content-Type: application/json" -H "X-Admin-Kljuc: $ADMIN_KLJUC" \
  --data "{\"ime\":\"OK moka $CAS\",\"skupinaId\":3,\"energijaKcal\":364}")
TELO=$(cat "$TMP/telo"); MOKA="$(stevilka id)"
[ -n "$MOKA" ] || { echo "Testnega živila ni bilo mogoče dodati: $TELO"; exit 1; }

recept() { # IME JAVEN
  echo "{\"ime\":\"OK $1 $CAS\",\"javen\":$2,\"steviloPorcij\":2,\"sestavine\":[{\"ziviloId\":$MOKA,\"kolicina\":200,\"enota\":\"g\"}],\"koraki\":[\"Speci.\"]}"
}
J="$(recept Palacinke true)"; klic POST /api/recepti "$J" "$ZETON_A"; preveri "A objavi javen recept Palacinke" 201
JAVEN="$(stevilka id)"
vsebuje "recept je označen kot javen" '"javen":true'
J="$(recept Skrivnost false)"; klic POST /api/recepti "$J" "$ZETON_A"; preveri "A shrani zaseben recept Skrivnost" 201
ZASEBEN="$(stevilka id)"
klic GET "/api/recepti/$JAVEN" "" "$ZETON_B"
preveri "B vidi javni recept" 200
klic GET "/api/recepti/$ZASEBEN" "" "$ZETON_B"
preveri "B ne vidi zasebnega recepta" 404
J="$(recept Vdor true)"; klic PUT "/api/recepti/$JAVEN" "$J" "$ZETON_B"
preveri "B ne more urejati tujega javnega recepta" 404

echo
echo "1) Preveri z oddajo ocene od 1 do 5"
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":5}' "$ZETON_B"
preveri "B odda oceno 5" 201
vsebuje "odgovor vsebuje oceno 5 in avtorja" '"uporabnik":"Tester B","ocena":5,"komentar":null'

echo "2) Preveri z dodajanjem komentarja pod recept"
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":4,"komentar":"Dobro, malo presladko"}' "$ZETON_C"
preveri "C odda oceno 4 s komentarjem" 201
vsebuje "komentar je shranjen" '"ocena":4,"komentar":"Dobro, malo presladko"'

echo "6) Preveri z oddajo komentarja brez ocene (sistem to dovoljuje)"
klic POST "/api/recepti/$JAVEN/ocene" '{"komentar":"Naredil sem jih se enkrat, odlicne!"}' "$ZETON_B"
preveri "B odda samo komentar" 201
vsebuje "ocena je prazna" '"ocena":null,"komentar":"Naredil sem jih se enkrat, odlicne!"'
klic POST "/api/recepti/$JAVEN/ocene" '{"komentar":"   "}' "$ZETON_B"
preveri "brez ocene in brez komentarja je zavrnjeno" 400

echo "3) Preveri s prikazom oddanih komentarjev"
klic GET "/api/recepti/$JAVEN/ocene" "" "$ZETON_A"
preveri "A (avtor) pogleda ocene in komentarje" 200
vsebuje "prikazan komentar C" '"komentar":"Dobro, malo presladko"'
vsebuje "prikazan komentar B" '"komentar":"Naredil sem jih se enkrat, odlicne!"'
if echo "$TELO" | grep -o '"komentar":"[^"]*"' | head -1 | grep -qF 'odlicne'; then
  ok "najnovejši komentar je prvi"
else napaka "najnovejši komentar bi moral biti prvi" "$TELO"; fi

echo "4) Preveri s prikazom ocen drugih uporabnikov"
vsebuje "ocena uporabnika B" '"uporabnik":"Tester B","ocena":5'
vsebuje "ocena uporabnika C" '"uporabnik":"Tester C","ocena":4'
vsebuje "povprečje 4.5 iz 2 ocen (komentar brez ocene ne šteje)" '"povprecnaOcena":4.5,"steviloOcen":2'
klic GET "/api/recepti/$JAVEN/ocene" "" "$ZETON_C"
vsebuje "tudi drugi uporabnik (C) vidi vse ocene" '"povprecnaOcena":4.5,"steviloOcen":2'
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":3}' "$ZETON_B"
preveri "B spremeni mnenje in odda oceno 3" 201
klic GET "/api/recepti/$JAVEN/ocene" "" "$ZETON_A"
vsebuje "šteje zadnja ocena vsakega uporabnika: (3 + 4) / 2 = 3.5" '"povprecnaOcena":3.5,"steviloOcen":2'

echo "5) Preveri z zavrnitvijo ocene, ki je manjša od 1 ali večja od 5"
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":0}' "$ZETON_C"
preveri "ocena 0 je zavrnjena" 400
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":6,"komentar":"Super"}' "$ZETON_C"
preveri "ocena 6 je zavrnjena (tudi s komentarjem)" 400
klic POST "/api/recepti/$JAVEN/ocene" '{"ocena":-3}' "$ZETON_C"
preveri "ocena -3 je zavrnjena" 400
klic GET "/api/recepti/$JAVEN/ocene" "" "$ZETON_A"
vsebuje "zavrnjene ocene niso shranjene (še vedno 2 oceni)" '"steviloOcen":2'

echo "7) Dodatno"
klic GET "/api/recepti/$ZASEBEN/ocene" "" "$ZETON_B"
preveri "ocen zasebnega tujega recepta ni mogoče videti" 404
klic POST "/api/recepti/$ZASEBEN/ocene" '{"ocena":5}' "$ZETON_B"
preveri "zasebnega tujega recepta ni mogoče oceniti" 404
klic GET "/api/recepti/$ZASEBEN/ocene" "" "$ZETON_A"
vsebuje "avtor vidi svoj zaseben recept brez ocen" '"povprecnaOcena":null,"steviloOcen":0,"mnenja":[]'
klic GET "/api/recepti/$JAVEN/ocene"
preveri "brez prijave ni dostopa" 401

rm -rf "$TMP"
echo
echo "== Rezultat: $USPELO uspešnih, $PADLO neuspešnih =="
[ "$PADLO" = "0" ]
