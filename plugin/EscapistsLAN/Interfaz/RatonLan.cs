using System;
using System.Collections.Generic;
using System.Reflection;
using EscapistsLAN.Logica;
using HarmonyLib;
using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EscapistsLAN.Interfaz
{
    internal static class RatonLan
    {
        private static InterfazLan interfaz;
        private static PausaLan pausa;
        private static MethodInfo actualizarModo;
        private static readonly List<RaycastResult> impactos = new List<RaycastResult>();

        public static void Poner(Harmony harmony, InterfazLan panel, PausaLan pausaLan)
        {
            interfaz = panel;
            pausa = pausaLan;
            actualizarModo = AccessTools.Method(typeof(T17RewiredStandaloneInputModule), "UpdateActiveConfig");
            MethodInfo procesar = AccessTools.DeclaredMethod(typeof(T17RewiredStandaloneInputModule), "Process");
            if (actualizarModo == null || procesar == null)
                throw new MissingMethodException("No se encontró el módulo de ratón del juego.");
            harmony.Patch(procesar, prefix: new HarmonyMethod(typeof(RatonLan), "AntesDeProcesar"));
        }

        // El juego detecta el cambio de teclado a ratón después de Process. Si el ratón estaba apagado, para entonces
        // ya descartó la pulsación (también en sus propios botones: MEDIDO 16-dic sin el mod, 4 de 4 en el menú). En el
        // menú LAN, en su ficha y en los botones propios de la pausa se adelanta ese cambio en el mismo fotograma del clic.
        private static void AntesDeProcesar(T17RewiredStandaloneInputModule __instance, bool ___m_bProcessMouseEvents)
        {
            if (___m_bProcessMouseEvents || !__instance.m_bCanBeMouseOwner || interfaz == null || !ReInput.isReady) return;
            var raton = ReInput.controllers.Mouse;
            if (raton == null || !raton.GetButtonDown(0)) return;
            try
            {
                T17EventSystem eventos = Piezas.SistemaDeEventos();
                if (eventos == null || eventos.m_RewiredInputModule != __instance) return;
                if (!interfaz.PantallaAbierta)
                {
                    // Fuera de la pantalla LAN, solo si el clic cae en la ficha del menú o en un botón propio (los de la ficha
                    // PARTIDA LAN de la pausa: perdían el primer clic tras el teclado, B4 del 16-dic; y la opción LAN del
                    // selector de MODO, un clon de las del juego sin Resalte: auditoría raton-pausa-primer-clic-perdido).
                    // Los del juego se quedan como son.
                    PointerEventData puntero = new PointerEventData(eventos) { position = raton.screenPosition };
                    eventos.RaycastAll(puntero, impactos);
                    GameObject destino = impactos.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(impactos[0].gameObject);
                    bool ficha = destino != null && interfaz.Ficha != null && destino == interfaz.Ficha.gameObject;
                    bool lanModo = destino != null && pausa != null && pausa.ItemLan != null && destino == pausa.ItemLan.gameObject;
                    bool propio = destino != null && destino.GetComponent<Resalte>() != null;
                    // Y los botones de una caja de diálogo LAN: en la prisión perdían el primer clic (revisión 17-dic).
                    bool deCajaLan = destino != null && interfaz.EsBotonDeCajaLan(destino);
                    if (!PrimerClic.SeAdelanta(false, destino != null, ficha, lanModo, propio, deCajaLan)) return;
                }
                actualizarModo.Invoke(__instance, null);
            }
            catch (Exception e)
            {
                // Si el juego cambia este módulo, deja que su Process se ejecute normalmente.
                if (interfaz.Registro != null)
                    interfaz.Registro.LogWarning("Interfaz LAN: se desactivó la corrección del ratón: " + e.GetBaseException().Message);
                interfaz = null;
            }
            finally { impactos.Clear(); }
        }
    }
}
