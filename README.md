# Sušenkov

**Sušenkov** je 3D low-poly hra vytvořená v **Unity** pro **PC**.

Hráč se pohybuje po městě, sbírá sušenky rozházené po světě, obchoduje s NPC, prodává věci v zastavárně a za peníze si kupuje vylepšení. Část města se odemyká postupem (level / autobusové zóny).

## Stažení

**[Stáhnout instalační soubor `Susenkov installator.exe`](https://github.com/stepprok/susenkov_game/raw/refs/heads/main/installator.exe?download=)**

Stáhni soubor a spusť ho.

## Příběh

Po útoku na továrny, kde se vyrábějí slavné Sušenkovské sušenky, se sušenky rozletěly po celém městě. Hráč je má posbírat, plnit úkoly a dostat se dál do města.

Hlavní smyčka:

**Prozkoumávání → sbírání sušenek → úkoly / obchod s NPC → prodej v zastavárně → upgrady → další části města**

### Hlavní mechaniky (ve hře)
- Pohyb po městě (chůze, sprint, crouch, skok)
- Sbírání sušenek (klik / vysavač)
- **Sušenkový déšť** a pak doplňování sušenek kolem hráče
- Úkoly (questy) v HUD, přepínání klávesou **Q**
- NPC a směna sušenek za předměty
- Zastavárna (prodej předmětů)
- Upgrady postavy (menu **U**)
- Batoh s kapacitou (**I**)
- Vysavač na sušenky (**V**)
- Svítilna na baterie (**T**)
- Denní a noční cyklus
- Dynamické počasí (déšť, bouřka, mlha)
- Autobus mezi zastávkami a zónami
- Ukládání postupu (auto / **F5** / pauza)
- Účty (přezdívka / GitHub) a vlastní save

## Ovládání (základ)
| Klávesa | Akce |
|--------|------|
| **WASD** | Pohyb |
| **Shift** | Sprint |
| **Ctrl / C** | Crouch |
| **I** | Batoh |
| **U** | Vylepšení |
| **V** | Vysavač (držet LMB = vysávat) |
| **T** | Svítilna |
| **E** | Interakce (zastávka, prodej v obchodě) |
| **Q** | Skrýt / ukázat úkoly |
| **Esc** | Pauza |
| **F5** | Rychlé uložení |

## Sušenky

Hráč sbírá hlavně **sušenky** ve světě (po dešti a kolem sebe). Začíná s kapacitou batohu **20** kusů; kapacitu zvyšuje upgrade **Batoh**.

Další předměty hráč získává **směnou s NPC** a prodává je v **zastavárně**. Ceny se mohou měnit podle herních „akcií“.

## Upgrady

Peníze ze zastavárny jdou do vylepšení:

- **Rychlé ruce** – kratší pauza mezi sběry
- **Větší ruce** – sběr více sušenek najednou
- **Batoh** – větší kapacita
- **Vysavač** – sběr sušenek ve směru pohledu
- **Svítilna / baterie** – světlo v noci a tmě

> **Výdrž** (stamina na sprint) byla odstraněna – sprint už nestojí výdrž.

## Svět

Hra probíhá v **městě** s okolní krajinou (terén, řeka, silnice, lampy, mosty).

**Autobus** převáží mezi zastávkami. Mapa je rozdělená do **zón** – vyšší zóny se odemykají levelem. Mezi některými zónami je plánovaná **loď** (zatím není hotová).

Další lokace (finální továrna, interiéry) jsou v plánu / částečně v návrhu, ne vše je hotové.

## Počasí a eventy

### Počasí
- Den / noc
- Déšť
- Bouřka (blesky, hrom)
- Mlha

### Eventy
- **Sušenkový déšť** – sušenky padají z nebe (jednou za průběh; stav se ukládá)
- Po dešti se sušenky **doplňují před hráčem** a **mažou za ním**
- Obchodníci NPC s nabídkami směny

## Vizuální styl a zvuk

- **Low-poly 3D**
- Ambient města a parku
- Hudba v menu i ve hře
- SFX (klikání, obchod, vylepšení, sběr)

## Technologie
- **Engine:** Unity  
- **Platforma:** PC  
- **Rok:** 2026  
- **Styl:** 3D Low Poly  

## Tým
- **Štěpán Prokop**
- **Jiří Lhota**
- **Maxmilián Zálešák**

## Rozsah projektu (stav)

Hotové / hratelné jádro:
- město + pohyb
- sušenky, batoh, vysavač, svítilna
- NPC obchod, zastavárna, upgrady
- questy, save, účty
- autobus se zónami
- čas, počasí, nastavení, pauza

V plánu / rozpracované:
- více oblastí a „metroidvania“ postupu do výšky / podzemí
- loď mezi zónami
- více druhů sušenek a eventů
- žebříček (zatím zástupný)
- achievementy

## Verze hry

`prefixX.Y.Z`

- **prefix** – např. `d` = developer build  
- **X** – větší update  
- **Y** – nová mechanika  
- **Z** – patche a bugfixy  

Příklad: `d0.2` = vývojářský build, menší sada změn a oprav.

---

## Stav projektu

Projekt je **aktivně ve vývoji**. Některé systémy a oblasti jsou ještě v návrhu nebo nedokončené. Vývojářské buildy slouží hlavně k testování a hlášení chyb.
