# GamePanel — giochi, grafica e configurazioni

GamePanel è un’app Windows per importare i giochi dal loro EXE, organizzarli in libreria e gestire le configurazioni grafiche compatibili. Analisi locale, backup, ripristino e varianti Originale/Remix seguono la copia selezionata.

Le funzioni vengono proposte in base al gioco, al renderer e all'hardware rilevati. GamePanel non aggiunge DLSS o HDR a un titolo che non li supporta.

## Download

**[Scarica GamePanel dal Microsoft Store](https://apps.microsoft.com/detail/9NP833B30WVB)**

La versione pubblicata è **alpha.17** (pacchetto **1.0.17.0**), per **Windows 11 x64** e con interfaccia italiana. Le modifiche descritte nel changelog sono disponibili nella build di anteprima GitHub.

Al primo avvio, importa dalla **Libreria** l’eseguibile di un gioco già installato. Giochi, salvataggi e pacchetti Remix non sono inclusi.

Per recuperare libreria e backup da una precedente installazione, segui la [guida a migrazione e recupero dei dati](docs/DATA-PRESERVATION.md).

<details>
<summary>Build portabile di anteprima</summary>

[Scarica la build Windows x64 con le modifiche della PR #9](https://github.com/luigip11/GamePanel/actions/runs/52512417709/artifacts/18140468113). L’artifact richiede l’accesso a GitHub e ha una scadenza indicata nella pagina di download. Estrai lo ZIP in una cartella nuova e apri **GamePanel.exe**. Il runtime è incluso.

</details>

## Changelog · GamePanel 1.0.0

- **Primo avvio.** La libreria vuota offre due azioni: importare un gioco o recuperare una libreria da un archivio ZIP o dalla versione portatile.
- **Lingua dell’interfaccia.** In **Impostazioni** puoi scegliere **Sistema**, **Italiano** o **English**. La scelta si applica al prossimo avvio. La localizzazione copre anche profili grafici, backup, recupero, diagnosi e configurazioni Remix. Le librerie esterne e Windows possono fornire messaggi nella propria lingua.
- **Barra laterale.** Libreria, Gioco e Grafica sono seguiti da **Grafica avanzata**, che raggruppa **DLSS**, **ReShade / SDR**, **HDR** e **Schermo**. Ripristino, Diagnosi e Impostazioni sono voci principali. ReShade / SDR ha un’icona a tavolozza.
- **Selezione dell’eseguibile.** Il controllo **Importa o cambia eseguibile** compare nella parte superiore di **Gioco** e **Grafica**. L’importazione resta disponibile anche dalla Libreria.

## Schermate

Catture dell’app Windows con dati dimostrativi.

**Primo avvio in inglese**

![Libreria vuota con le azioni per importare un gioco e recuperare una libreria](docs/images/preview-library-en.png)

**Menu Grafica avanzata**

![Menu Grafica avanzata aperto e controllo dell’eseguibile nella pagina Grafica](docs/images/preview-graphics-navigation.png)

**Impostazioni della lingua**

![Pagina Impostazioni con il selettore della lingua](docs/images/preview-language-settings.png)

Sono passati il [collaudo Windows portabile](https://github.com/luigip11/GamePanel/actions/runs/52512417709) e la [verifica di installazione MSIX](https://github.com/luigip11/GamePanel/actions/runs/52512417459). Le anteprime qui sotto e la build portabile collegata sono della PR #9. Il candidato della 1.0.0 usa il pacchetto Store 1.0.18.0.
