# GamePanel — giochi, grafica e configurazioni

GamePanel è un’app Windows per importare i giochi dal loro EXE, organizzarli in libreria e gestire le configurazioni grafiche compatibili. Analisi locale, backup, ripristino e varianti Originale/Remix seguono la copia selezionata.

Le funzioni vengono proposte in base al gioco, al renderer e all'hardware rilevati. GamePanel non aggiunge DLSS o HDR a un titolo che non li supporta.

## Download

**[Scarica GamePanel dal Microsoft Store](https://apps.microsoft.com/detail/9NP833B30WVB)**

La versione pubblicata è **alpha.17** (pacchetto **1.0.17.0**), per **Windows 11 x64** e con interfaccia italiana. Il candidato **GamePanel 1.0.0** è disponibile su GitHub. Il relativo aggiornamento per il Microsoft Store usa il pacchetto **1.0.19.0**.

Al primo avvio, importa dalla **Libreria** l’eseguibile di un gioco già installato. Giochi, salvataggi e pacchetti Remix non sono inclusi.

Per recuperare libreria e backup da una precedente installazione, segui la [guida a migrazione e recupero dei dati](docs/DATA-PRESERVATION.md).

<details>
<summary>Build portabile di anteprima</summary>

[Scarica GamePanel 1.0.0 per Windows x64](https://github.com/luigip11/GamePanel/actions/runs/52519345952/artifacts/18144885601). L’artifact richiede l’accesso a GitHub e ha una scadenza indicata nella pagina di download. Estrai lo ZIP in una cartella nuova e apri **GamePanel.exe**. Il runtime è incluso.

</details>

## Changelog · GamePanel 1.0.0

- **Primo avvio.** La libreria vuota offre due azioni: importare un gioco o recuperare una libreria da un archivio ZIP o dalla versione portatile.
- **Lingua dell’interfaccia.** In **Impostazioni** puoi scegliere **Sistema**, **Italiano** o **English**. La scelta si applica al prossimo avvio. La localizzazione copre anche profili grafici, backup, recupero, diagnosi e configurazioni Remix. Le librerie esterne e Windows possono fornire messaggi nella propria lingua.
- **Barra laterale.** Libreria, Gioco e Grafica sono seguiti da **Grafica avanzata**, che raggruppa **DLSS**, **ReShade / SDR**, **HDR** e **Schermo**. Ripristino, Diagnosi e Impostazioni sono voci principali. ReShade / SDR ha un’icona a tavolozza.
- **Selezione dell’eseguibile.** Il controllo **Importa o cambia eseguibile** compare nella parte superiore di **Gioco** e **Grafica**. L’importazione resta disponibile anche dalla Libreria.

## Schermate

**GamePanel 1.0.0 · pacchetto Microsoft Store 1.0.18.0**

Schermate della build finale in italiano, con dati dimostrativi.

**Libreria al primo avvio**

![Libreria italiana con le azioni per importare un gioco e recuperare una libreria](docs/images/1.0.18.0-it-libreria.png)

**Menu Grafica avanzata**

![Menu Grafica avanzata in italiano con DLSS, ReShade / SDR, HDR e Schermo](docs/images/1.0.18.0-it-grafica.png)

**Impostazioni della lingua**

![Pagina Impostazioni in italiano con il selettore della lingua](docs/images/1.0.18.0-it-impostazioni.png)

La 1.0.0 ha superato il [collaudo Windows portabile](https://github.com/luigip11/GamePanel/actions/runs/52519345952) e la [verifica di installazione e aggiornamento MSIX](https://github.com/luigip11/GamePanel/actions/runs/52519345894).
