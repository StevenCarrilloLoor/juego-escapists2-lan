# Escapists 2 LAN

Juega a **The Escapists 2** con tus amigos por la **red de casa** o por una **VPN** (ZeroTier, Tailscale, Radmin, Hamachi…), sin pasar por
los servidores del juego. Uno crea la partida y dice su dirección; los demás la escriben y entran.

### [Descargar el instalador](https://github.com/StevenCarrilloLoor/juego-escapists2-lan/releases/latest/download/Escapists-2-LAN-Instalar.exe)

Para Windows 10 y 11 y el juego de Steam. Pesa menos de 2 MB. Este enlace baja siempre la última versión. No uses el botón verde *Code*:
baja el código, no el instalador.

![El menú principal de The Escapists 2 con la ficha nueva «Jugar por LAN»](docs/menu.png)

## Instalar

Lo hace **cada jugador** en su PC. Todos necesitan este mod y la misma versión del juego.

1. **Descarga** `Escapists-2-LAN-Instalar.exe` con el enlace de arriba. Si el navegador avisa de que no es una descarga habitual, abre el
   menú de esa descarga (los tres puntos) y elige **Conservar**. Si vuelve a preguntar, **Mostrar más** → **Conservar de todos modos**.
2. Cierra The Escapists 2 y **abre el archivo**. Si Windows dice que protegió tu PC, pulsa **Más información** y luego **Ejecutar de todas
   formas**: sale porque el programa no está firmado. No necesita internet.
3. Se abre una ventana de texto que encuentra el juego sola y te da opciones numeradas. Escribe **1** (*Instalar*) y pulsa **Intro**.
4. Cuando diga *Listo para jugar*, escribe el número de **Jugar** y pulsa Intro, o abre el juego desde Steam como siempre.

```
Juego: D:\SteamLibrary\steamapps\common\The Escapists 2
El mod no está instalado.

  1. Instalar
  2. Elegir otra carpeta del juego
  3. Salir

Escribe un número y pulsa Intro:
```

**Cómo saber que funciona:** en el menú principal del juego aparece la ficha **JUGAR POR LAN**, entre *Historial delictivo* y *Prisiones
personalizadas*.

**Solo añade archivos: no reemplaza ninguno del juego ni toca tus partidas.** Tampoco reparte el juego: cada persona necesita el suyo.

**Qué añade a la carpeta del juego:** el mod y **BepInEx 5.4.23.6**, el programa libre que carga mods en juegos como este (`winhttp.dll`,
`doorstop_config.ini`, `.doorstop_version` y la carpeta `BepInEx`). Si ya tienes BepInEx 5 de 32 bits,
usa el tuyo: pone el mod y, si hace falta, ajusta `BepInEx.cfg` guardando una copia. Con BepInEx 6 o de 64 bits no instala nada y te dice
por qué.

<details>
<summary>Instalarlo a mano, sin el instalador</summary>

1. Descarga [`Escapists-2-LAN-a-mano.zip`](https://github.com/StevenCarrilloLoor/juego-escapists2-lan/releases/latest/download/Escapists-2-LAN-a-mano.zip),
   cierra el juego y descomprímelo (clic derecho → *Extraer todo*).
2. En Steam: clic derecho en The Escapists 2 → *Administrar* → *Explorar archivos locales* (o *Ver archivos locales*). Se abre la carpeta del juego.
3. Copia ahí **todo lo que hay dentro** de la carpeta `Copiar en la carpeta del juego`. Debe quedar así:

   ```
   The Escapists 2\
   ├─ TheEscapists2.exe
   ├─ winhttp.dll
   ├─ doorstop_config.ini
   ├─ .doorstop_version
   └─ BepInEx\
      ├─ core\
      └─ plugins\
         └─ EscapistsLAN\
            └─ EscapistsLAN.dll
   ```

   Si ya usas BepInEx 5 de 32 bits (x86), copia solo la carpeta `EscapistsLAN` dentro de `BepInEx\plugins`.
4. Abre el juego desde Steam.

Para quitarlo, mira «Quitarlo o actualizarlo». El instalador también reconoce un mod copiado a mano.

</details>

## Antes de jugar

- **La misma red:** el mismo Wi-Fi o cable, o la misma VPN. Con una VPN no basta con tener el mismo programa: uno crea una red en ZeroTier,
  Radmin, Hamachi… y los demás entran en **esa misma red** antes de jugar. En ZeroTier, quien la creó tiene que **autorizar** a cada uno en
  la web de ZeroTier; si no, parece que entraste y no te ves con nadie.
- **La misma versión del juego y del mod.** Si alguien actualiza el mod, que actualicen todos: el juego avisa si no coinciden y dice cuál falta.
- **Hasta 4 jugadores.**

## Jugar

**Quien crea la partida:**

1. *JUGAR POR LAN* → *CREAR PARTIDA*. Sale tu dirección en grande: díctasela a tus amigos o pulsa *COPIAR DIRECCIÓN*. Si la VPN está abierta,
   muestra primero la de la VPN.
2. La primera vez, Windows puede preguntar si deja que el juego use la red: **permítelo** y, si salen dos casillas (redes privadas y públicas),
   marca las dos; si no, los demás no podrán entrar.
3. *ELEGIR PRISIÓN*, elige la prisión y empieza. Al escoger tu personaje, la partida se abre sola a tus amigos.

![La pantalla de quien crea la partida, con la dirección en grande y la lista de jugadores](docs/crear-partida.png)

**Los demás:** *JUGAR POR LAN* → *UNIRSE A UNA PARTIDA*, escribe la dirección y pulsa *UNIRSE*. Si la partida aún no empezó, espera y entra solo
en cuanto empiece. La próxima vez basta con *VOLVER A ENTRAR*.

![La pantalla para unirse, con las cuatro casillas de la dirección](docs/unirse.png)

- Dentro de la prisión, la pausa muestra la ficha *PARTIDA LAN* con la dirección, por si entra alguien más.
- Si quien la creó vuelve al menú, los demás se quedan sin conexión, pero su partida LAN sigue encendida. Para apagarla: *JUGAR POR LAN* →
  *CERRAR PARTIDA LAN*, o *Pausa* → *Modo* → *Local*, o cerrar el juego.
- *TU NOMBRE*, en la misma pantalla, cambia cómo te ven los demás en estas partidas.

## Si algo falla

| Qué pasa | Qué hacer |
|---|---|
| Windows bloquea el instalador y no deja abrirlo de ninguna forma | Es el *Control inteligente de aplicaciones* de Windows 11, que no admite excepciones para programas sin firmar. Puedes copiar el mod a mano (arriba, «Instalarlo a mano»); no comprobamos si también bloquea el mod |
| El instalador no encuentra el juego | En Steam: clic derecho en The Escapists 2 → *Administrar* → *Explorar archivos locales* (o *Ver archivos locales*). Arrastra esa carpeta a la ventana del instalador y pulsa Intro |
| No sale la ficha *JUGAR POR LAN* | Cierra el juego y abre el instalador: si falta algo, lo dice y ofrece *Reparar*. A veces un antivirus borra `winhttp.dll`; si vuelve a pasar, dile al antivirus que lo permita |
| «NO RESPONDE NADIE EN …» | La dirección no es esa, la partida no está creada, no están en la misma red o VPN (en ZeroTier, puede faltar que te autoricen), o Windows la bloquea en el PC de quien la creó (fila siguiente) |
| Windows bloquea la partida | En el PC de quien la crea, con el juego cerrado, abre el instalador y elige *Dejar que tus amigos entren en las partidas que crees*: explica qué cambia, pide permiso de administrador y se puede deshacer. Si esa opción no sale, lo normal es que Windows ya lo permita. Sin el instalador: *Seguridad de Windows* → *Firewall y protección de red* → *Permitir una aplicación a través del firewall*, y marca *The Escapists 2* en privadas y públicas |
| «… NO TE DEJA ENTRAR» | Su PC contesta, pero no tiene la partida creada o no reconoce tu red. A quien la creó le sale *NO SE DEJÓ ENTRAR A …*: que lo pulse y elija *Dejarle entrar* |
| «Versiones distintas» del mod o del juego | Descarguen todos el instalador otra vez con el enlace de arriba, o actualicen el juego en Steam |
| «Otro programa está usando el puerto» | Pulsa *Usar otro puerto*. Ahora tu dirección lleva un número más: los demás lo escriben en *Me han dado también un puerto* |
| Se corta al rato | Miren si la VPN se cayó. La partida sigue abierta: *VOLVER A ENTRAR* |

Si nada de esto sirve, el juego guarda lo que hizo el mod en `BepInEx\LogOutput.log`, dentro de su carpeta. Ese archivo lleva nombres y
direcciones IP: mándaselo solo a quien te ayude y no lo publiques.

## Quitarlo o actualizarlo

Con el juego cerrado, abre el instalador. Si ya no lo tienes, descárgalo otra vez con el enlace de arriba.

- **Quitarlo:** *Quitar el mod*. Quita solo lo que él puso y deja el juego como estaba; tus partidas y tus otros mods no se tocan. Te pregunta si
  borra también tus ajustes (tu nombre y las últimas direcciones): escribe **s** para borrarlos o pulsa Intro para conservarlos.
- **Actualizarlo:** descarga el instalador otra vez, ábrelo y elige la opción 1 (*Poner la …*).
- **Le faltan archivos:** *Reparar*.

Si lo copiaste a mano, borra la carpeta `BepInEx\plugins\EscapistsLAN`. Si no usas otros mods, borra también `BepInEx`, `winhttp.dll`,
`doorstop_config.ini` y `.doorstop_version`.

## Seguridad

- Nadie comprueba quién es quién y las partidas no llevan contraseña: puede entrar cualquiera que esté en tu red o tu VPN y tenga el mod.
  No abras estos puertos en el router.
- Mientras la partida LAN está encendida, el PC de quien la creó escucha en los puertos TCP 5055 y 5056
  (o en los dos siguientes, si elegiste *Usar otro puerto*). Solo acepta direcciones de redes de casa
  y de tu VPN; a cualquier otra tienes que darle paso tú.
- El mod no se conecta a ningún sitio de internet. Con la partida LAN apagada, el juego en línea normal funciona igual que sin el mod.
- El instalador solo pide permiso de administrador si eliges *Dejar que tus amigos entren en las partidas que crees*, y otra vez al quitar ese
  permiso o el mod.

## Qué se probó y qué no

Con el juego real de Steam (la versión del 17 de diciembre de 2026):

- **Dos copias abiertas a la vez en un PC**, manejadas por guiones: crear, unirse, jugar los dos en la misma prisión, cancelar a medias, volver a
  entrar y cerrar. Con el mod apagado, el juego se comporta igual que sin él.
- **Con problemas de red**, simulados: el puerto ocupado por otro programa, una VPN lenta que se corta unos segundos y una red que el mod
  no reconoce.
- **Dos PC distintos por una VPN (Tailscale):** el segundo jugador entró en la misma sala, el 4 de diciembre, con la versión 0.1.0 del mod.

**Todavía no se probó:** tres o cuatro jugadores a la vez, los modos contra otros jugadores, Steam sin conexión de verdad (solo simulado) y un
mando de verdad.

## Para quien quiera compilarlo

Hace falta el juego instalado, porque el mod se compila contra sus archivos, y el paquete oficial `BepInEx_win_x86_5.4.23.6.zip`
([BepInEx](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)) descomprimido. No hace falta Visual Studio: usa el compilador de .NET
Framework que trae Windows.

```powershell
$juego = "D:\SteamLibrary\steamapps\common\The Escapists 2\TheEscapists2_Data\Managed"
$bepinex = "C:\ruta\al\BepInEx_win_x86_5.4.23.6"
powershell -NoProfile -ExecutionPolicy Bypass -File plugin\compilar.ps1 -Managed $juego -BepInEx "$bepinex\BepInEx\core"
powershell -NoProfile -ExecutionPolicy Bypass -File distribucion\compilar.ps1 -BepInEx $bepinex
```

El instalador queda en `distribucion\bin\Escapists-2-LAN-Instalar.exe`. Con órdenes, sin menú: `comprobar`, `instalar`, `quitar` y `ayuda`.

El juego conecta a los jugadores a través de Photon, un servicio en la nube. El mod lleva dentro un servidor propio que habla ese mismo
protocolo y corre en el PC de quien crea la partida; `servidor\` es ese servidor, `plugin\` el mod y `distribucion\` el instalador.

## Créditos

- [BepInEx](https://github.com/BepInEx/BepInEx) y Unity Doorstop (LGPL-2.1), HarmonyX, MonoMod y Mono.Cecil (MIT). Van dentro sin cambios; sus
  licencias están en `distribucion\LICENCIAS-BepInEx.txt` y en el propio instalador (`Escapists-2-LAN-Instalar.exe licencias`).
- Mod de aficionados, sin relación con Team17, Mouldy Toof Studios ni Exit Games (Photon).
