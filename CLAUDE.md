# Regole del progetto Stilo.Office

## Lingue: ogni funzione nasce con i suoi testi tradotti
Ogni volta che aggiungi o cambi una funzione con testo visibile (menu, dialoghi, tooltip, etichette, voci di cronologia, messaggi), nello stesso lavoro:

1. Usa sempre una chiave di localizzazione (`Loc.T` / `Tx(chiave, ripiego)`), mai testo fisso nel codice.
2. Aggiungi la chiave in **tutti** i file `Stilo.Office.App/locales/*.pkl`: `it`, `en`, `de`, `es`, `fr`, `pt`. Mai lasciare un file senza la chiave.
3. Il testo italiano di ripiego nel codice non sostituisce i file: con l'interfaccia in inglese deve comparire l'inglese.
4. Prima di chiudere, verifica che ogni chiave usata nel codice esista in tutti i file (es. estrai le `Tx("…")` e confrontale con i `.pkl`).

## Changelog: ogni modifica visibile va in CHANGELOG.md
Dopo aver finito il lavoro (e dopo le regole sopra), aggiorna `CHANGELOG.md` nella sezione `[Unreleased]` (Added / Changed / Fixed), in inglese, una riga per funzione o correzione, indicando il modulo (es. "Images: …").

Nessun commit/push: li fa l'utente (regola globale).
