using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace CajasPop
{
    /// Datos del usuario guardados en %AppData%\CajasPopStudio: mis estilos, plantillas y autoguardado
    public static class Usuario
    {
        public static string Carpeta { get { string c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CajasPopStudio"); Directory.CreateDirectory(c); return c; } }
        public static string CarpetaPlantillas { get { string c = Path.Combine(Carpeta, "plantillas"); Directory.CreateDirectory(c); return c; } }
        public static string Autoguardado { get { return Path.Combine(Carpeta, "autoguardado.cajapop"); } }
        static string ArchivoEstilos { get { return Path.Combine(Carpeta, "misestilos.json"); } }

        // ---------- mis estilos ----------
        static List<Estilo> estilos;
        public static List<Estilo> MisEstilos
        {
            get
            {
                if (estilos == null)
                {
                    estilos = new List<Estilo>();
                    try
                    {
                        if (File.Exists(ArchivoEstilos))
                            using (FileStream f = File.OpenRead(ArchivoEstilos))
                                estilos = (List<Estilo>)new DataContractJsonSerializer(typeof(List<Estilo>)).ReadObject(f);
                    }
                    catch { estilos = new List<Estilo>(); }
                    foreach (Estilo e in estilos) e.Categoria = "Mis estilos";
                }
                return estilos;
            }
        }

        static void GuardarEstilos()
        {
            using (FileStream f = File.Create(ArchivoEstilos))
                new DataContractJsonSerializer(typeof(List<Estilo>)).WriteObject(f, MisEstilos);
        }

        public static void AgregarEstilo(Estilo e, string nombre)
        {
            Estilo c = e.Clonar();
            c.Nombre = nombre; c.Categoria = "Mis estilos";
            MisEstilos.RemoveAll(x => x.Nombre == nombre);
            MisEstilos.Insert(0, c);
            GuardarEstilos();
        }

        public static void QuitarEstilo(string nombre) { MisEstilos.RemoveAll(x => x.Nombre == nombre); GuardarEstilos(); }

        /// Mis estilos primero, luego los predeterminados
        public static IEnumerable<Estilo> TodosLosEstilos { get { return MisEstilos.Concat(Estilo.Predeterminados); } }

        // ---------- plantillas ----------
        public static List<string> Plantillas()
        {
            return Directory.GetFiles(CarpetaPlantillas, "*.cajapop").OrderBy(f => f).Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        }

        public static string RutaPlantilla(string nombre)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) nombre = nombre.Replace(c, '_');
            return Path.Combine(CarpetaPlantillas, nombre + ".cajapop");
        }
    }
}
