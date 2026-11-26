using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace CajasPop
{
    public enum TipoPatron { Solido, Degradado, Rayos, Velocidad, Semitono, Rayas, Estrellas, Cuadricula, Hexagonos, Pixeles, Burbujas, Petalos, Telarana, Ondas, Circuito, Llamas, Lunares, Cuadros, Diagonal, Confeti }
    public enum FormaVentana { Rectangular, Redondeada, EsquinasCortadas, Arco, SinVentana, Ovalo, Hexagono, Estrella, Silueta }
    public enum PosVentana { Centro, Derecha, Izquierda, Doble }
    public enum Producto { Caja, Blister }
    public enum EfectoTexto { Ninguno, Contorno, Degradado, Neon, Metalico, Sombra3D }
    public enum PanelCaja { Frente, LadoIzq, LadoDer, Trasera, Tapa, Fondo, Colgador }
    public enum FormaNumero { Cuadro, Circulo, Pildora, Hexagono, Estrella, Escudo, SinFondo }
    public enum FormaHuecoBase { Circulo, Ovalo, Rectangulo }

    // ---------------- Texto o imagen libre colocado por el usuario ----------------
    [DataContract]
    public class ElementoLibre
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
        [DataMember] public bool EsImagen;
        [DataMember] public PanelCaja Panel = PanelCaja.Frente;
        [DataMember] public string Texto = "TEXTO";
        [DataMember] public string Fuente = "Anton";
        [DataMember] public int Color = System.Drawing.Color.White.ToArgb();
        [DataMember] public int Color2 = System.Drawing.Color.Black.ToArgb();
        [DataMember] public EfectoTexto Efecto = EfectoTexto.Contorno;
        [DataMember] public float X = 0.5f, Y = 0.5f;      // centro, fracción del panel
        [DataMember] public float Ancho = 0.6f, Alto = 0.12f; // fracción del panel
        [DataMember] public float Rotacion;
        public byte[] Imagen;
        [DataMember] public string ImagenB64 { get { return Imagen == null ? null : Convert.ToBase64String(Imagen); } set { Imagen = string.IsNullOrEmpty(value) ? null : Convert.FromBase64String(value); } }

        public ElementoLibre Clonar() { return (ElementoLibre)MemberwiseClone(); }
        public string Etiqueta() { return (EsImagen ? "Imagen" : "Texto \"" + (Texto ?? "").Replace("\n", " ") + "\"") + " (" + NombrePanel(Panel) + ")"; }
        public static string NombrePanel(PanelCaja p)
        {
            switch (p) { case PanelCaja.LadoIzq: return "lado izq."; case PanelCaja.LadoDer: return "lado der."; case PanelCaja.Trasera: return "trasera"; case PanelCaja.Tapa: return "tapa"; case PanelCaja.Fondo: return "fondo"; case PanelCaja.Colgador: return "colgador"; default: return "frente"; }
        }
    }
    public enum FormaSticker { Circulo, Explosion, Escudo, Rectangulo, Hexagono }
    public enum PosSticker { AbajoDerecha, AbajoIzquierda, SobreVentana }
    public enum EstiloLado { Personaje, NombreVertical }

    // ---------------- Tamaños de caja ----------------
    public class TipoCaja
    {
        public string Nombre;
        public float AnchoIn, AltoIn, FondoIn;          // pulgadas
        public float VentArriba, VentAbajo, VentLados;  // fracciones del panel frontal
        public Producto Producto = Producto.Caja;
        public PosVentana? Ventanas;
        public bool Colgador;
        public TipoCaja(string n, float w, float h, float d, float va, float vb, float vl)
        { Nombre = n; AnchoIn = w; AltoIn = h; FondoIn = d; VentArriba = va; VentAbajo = vb; VentLados = vl; }
        public override string ToString() { return Nombre; }
        /// Caja para una figura de cierto alto (cm).
        /// Proporción original: escala la caja estándar (figura de 9.5 cm en caja de 11.4 × 15.9 × 8.9 cm).
        /// Compacta: alto = figura + 3.5 cm (base y aire), lo justo para que entre bien.
        public static TipoCaja ParaFigura(float altoCm, float anchoCm, float fondoCm, bool compacta)
        {
            float w, h, d;
            if (compacta)
            {
                h = altoCm + 3.5f;
                w = Math.Max(anchoCm + 2f, h * 0.70f);
                d = Math.Max(fondoCm + 2f, w * 0.75f);
            }
            else
            {
                float k = altoCm / 9.5f;
                w = Math.Max(11.43f * k, anchoCm + 2f);
                h = 15.88f * k;
                d = Math.Max(8.89f * k, fondoCm + 2f);
            }
            string n = string.Format("Figura {0:0} mm{1}", altoCm * 10f, compacta ? " (compacta)" : "");
            return new TipoCaja(n, w / 2.54f, h / 2.54f, d / 2.54f, compacta ? 0.22f : 0.22f, compacta ? 0.17f : 0.18f, 0.08f);
        }

        public string ConMedidas() { return string.Format("{0}   ·   {1:0} × {2:0} × {3:0} mm", Nombre, AnchoIn * 25.4f, AltoIn * 25.4f, FondoIn * 25.4f); }

        public static readonly List<TipoCaja> Predeterminadas = new List<TipoCaja>
        {
            new TipoCaja("Estándar (100 mm)",      4.50f, 6.25f, 3.50f, 0.24f, 0.20f, 0.09f),
            ParaFigura(12f, 0, 0, false),
            ParaFigura(12f, 0, 0, true),
            new TipoCaja("Super (150 mm)",         6.75f, 9.25f, 5.25f, 0.22f, 0.18f, 0.08f),
            new TipoCaja("Jumbo (250 mm)",        10.50f,14.25f, 8.00f, 0.20f, 0.17f, 0.07f),
            new TipoCaja("Mega (450 mm)",         15.00f,21.00f,11.50f, 0.18f, 0.15f, 0.06f),
            new TipoCaja("Deluxe (escena)",        8.50f, 7.50f, 5.50f, 0.22f, 0.18f, 0.07f),
            new TipoCaja("Rides (vehículo)",       9.00f, 8.50f, 6.00f, 0.20f, 0.18f, 0.06f),
            new TipoCaja("Moments / 2-Pack",       7.50f, 6.25f, 3.50f, 0.24f, 0.20f, 0.07f),
            new TipoCaja("3-Pack",                10.25f, 6.25f, 3.50f, 0.24f, 0.20f, 0.05f),
            new TipoCaja("Town (con edificio)",    9.00f, 7.25f, 5.25f, 0.22f, 0.18f, 0.06f),
            new TipoCaja("Portada / Cover",        7.00f, 9.00f, 4.00f, 0.22f, 0.18f, 0.08f),
            new TipoCaja("Deluxe alto",            6.50f,10.00f, 5.00f, 0.20f, 0.17f, 0.08f),
            new TipoCaja("Pocket / llavero",       2.50f, 3.75f, 2.00f, 0.26f, 0.22f, 0.10f),
            new TipoCaja("Mini / Bitty",           2.00f, 2.75f, 1.50f, 0.26f, 0.22f, 0.10f),
            new TipoCaja("Caja con colgador",      4.50f, 6.25f, 3.50f, 0.24f, 0.20f, 0.09f) { Colgador = true },
            new TipoCaja("Doble (2 figuras, 2 ventanas)", 8.00f, 6.25f, 3.50f, 0.24f, 0.20f, 0.05f) { Ventanas = PosVentana.Doble },
            new TipoCaja("Blíster de llavero (tarjeta)", 3.50f, 5.50f, 0.40f, 0.30f, 0.20f, 0.12f) { Producto = Producto.Blister },
            new TipoCaja("Blíster grande (tarjeta)",     5.50f, 8.00f, 0.40f, 0.28f, 0.18f, 0.10f) { Producto = Producto.Blister },
        };
    }

    // ---------------- Estilo visual ----------------
    [DataContract]
    public class Estilo
    {
        [DataMember] public string Nombre = "Personalizado";
        [DataMember] public string Categoria = "Personalizado";
        [DataMember] public int Fondo, ColPatron, Acento, Banda, TextoNombre, TextoFranquicia, Contorno, Solapas;
        [DataMember] public TipoPatron Patron;
        [DataMember] public string FuenteNombre = "Lilita One", FuenteFranquicia = "Oswald", FuenteNumero = "Oswald", FuenteInsignia = "Lilita One";
        [DataMember] public bool NombreNegrita, FranquiciaNegrita = true;
        [DataMember] public float IntensidadPatron = 0.45f;
        [DataMember] public bool EfectoTexto;
        [DataMember] public EfectoTexto EfectoNombre, EfectoFranquicia;

        [OnDeserializing]
        void AlDeserializar(StreamingContext c) { IntensidadPatron = 0.45f; FranquiciaNegrita = true; FuenteInsignia = "Lilita One"; }

        static Estilo()
        {
            Predeterminados.InsertRange(0, new[]
            {
                E("Custom", "Custom rojo",     TipoPatron.Solido, "E53935", "C62828", "111111", "B71C1C", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
                E("Custom", "Custom azul",     TipoPatron.Solido, "1E88E5", "1565C0", "111111", "0D47A1", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
                E("Custom", "Custom verde",    TipoPatron.Solido, "43A047", "2E7D32", "111111", "1B5E20", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
                E("Custom", "Custom morado",   TipoPatron.Solido, "8E24AA", "6A1B9A", "111111", "4A148C", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
                E("Custom", "Custom negro",    TipoPatron.Solido, "212121", "000000", "FFFFFF", "000000", "FFFFFF", "FFFFFF", "000000", "Anton", "Anton", "Anton"),
                E("Custom", "Custom amarillo", TipoPatron.Solido, "FDD835", "F9A825", "111111", "111111", "FDD835", "111111", "FFFFFF", "Anton", "Anton", "Anton"),
                E("Custom", "Custom rosa",     TipoPatron.Solido, "EC407A", "D81B60", "111111", "880E4F", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
                E("Custom", "Custom naranja",  TipoPatron.Solido, "FB8C00", "EF6C00", "111111", "BF360C", "FFFFFF", "FFFFFF", "111111", "Anton", "Anton", "Anton"),
            });
            Predeterminados.AddRange(new[]
            {
                E("Anime", "Saiyajin dorado",      TipoPatron.Velocidad, "FFC107", "FFF59D", "1A1A1A", "1A1A1A", "FFC107", "1A1A1A", "FFFFFF", "Bangers", "Dela Gothic One", "Bangers"),
                E("Anime", "Pirata del mar",       TipoPatron.Ondas,     "0277BD", "4FC3F7", "FFD600", "C62828", "FFFFFF", "FFD600", "0D2E4E", "Luckiest Guy", "Bangers", "Luckiest Guy"),
                E("Anime", "Cazador de demonios",  TipoPatron.Cuadros,   "2E7D32", "111111", "E53935", "111111", "FFFFFF", "FFFFFF", "000000", "Dela Gothic One", "Reggae One", "Dela Gothic One"),
                E("Anime", "Titanes",              TipoPatron.Rayas,     "4E342E", "6D4C41", "A1887F", "3E2723", "EFEBE9", "EFEBE9", "000000", "Black Ops One", "Oswald", "Black Ops One"),
                E("Anime", "Hechicero oscuro",     TipoPatron.Llamas,    "0D0D2B", "3949AB", "64FFDA", "0D0D2B", "64FFDA", "E8EAF6", "000000", "Potta One", "Dela Gothic One", "Potta One"),
                E("Anime", "Idol kawaii",          TipoPatron.Lunares,   "FF8FB1", "FFFFFF", "7E57C2", "FFFFFF", "7E57C2", "FFFFFF", "7E57C2", "Hachi Maru Pop", "Mochiy Pop One", "Mochiy Pop One"),
                E("Anime", "Ninja naranja",        TipoPatron.Rayos,     "FF6D00", "FF9100", "1A237E", "1A237E", "FFFFFF", "FFFFFF", "1A237E", "Reggae One", "Dela Gothic One", "Reggae One"),
                E("Anime", "Monstruos de bolsillo",TipoPatron.Burbujas,  "FFEB3B", "FFF59D", "D32F2F", "1976D2", "FFFFFF", "1976D2", "FFFFFF", "Luckiest Guy", "Fredoka", "Luckiest Guy"),
                E("Ciencia ficción", "Nave espacial", TipoPatron.Cuadricula, "0D1B2A", "1B998B", "E0FBFC", "E0FBFC", "0D1B2A", "E0FBFC", "000000", "Orbitron", "Exo 2", "Orbitron"),
                E("Ciencia ficción", "Androide",      TipoPatron.Hexagonos,  "ECEFF1", "B0BEC5", "00ACC1", "263238", "FFFFFF", "263238", "FFFFFF", "Michroma", "Exo 2", "Michroma"),
                E("Ciencia ficción", "Marte",         TipoPatron.Rayos,      "BF360C", "E64A19", "FFCCBC", "3E2723", "FFCCBC", "FFCCBC", "3E2723", "Orbitron", "Audiowide", "Orbitron"),
                E("Superhéroes", "Caballero nocturno", TipoPatron.Solido,    "263238", "37474F", "FDD835", "FDD835", "111111", "FDD835", "000000", "Anton", "Bebas Neue", "Anton"),
                E("Superhéroes", "Gigante verde",      TipoPatron.Semitono,  "7CB342", "4E342E", "6A1B9A", "6A1B9A", "FFFFFF", "FFFFFF", "1B5E20", "Bangers", "Anton", "Bangers"),
                E("Superhéroes", "Velocista",          TipoPatron.Velocidad, "C62828", "FFC107", "FFC107", "FFC107", "C62828", "FFFFFF", "7F0000", "Russo One", "Anton", "Russo One"),
                E("Superhéroes", "Dios del trueno",    TipoPatron.Rayos,     "1A237E", "3949AB", "B0BEC5", "B0BEC5", "1A237E", "FFFFFF", "000000", "Cinzel Decorative", "Cinzel", "Cinzel"),
                E("Terror", "Payaso",              TipoPatron.Lunares,   "FFFFFF", "D50000", "D50000", "D50000", "FFFFFF", "D50000", "FFFFFF", "Creepster", "Frijole", "Creepster"),
                E("Terror", "Zombi",               TipoPatron.Llamas,    "33691E", "827717", "C6FF00", "1B1B1B", "C6FF00", "C6FF00", "000000", "Eater", "Butcherman", "Eater"),
                E("Fantasía", "Hada",              TipoPatron.Petalos,   "B2DFDB", "FFFFFF", "00897B", "FFFFFF", "00897B", "004D40", "FFFFFF", "Almendra", "Cinzel", "Cinzel"),
                E("Fantasía", "Vikingo",           TipoPatron.Hexagonos, "37474F", "546E7A", "FFB74D", "FFB74D", "263238", "ECEFF1", "000000", "Metamorphous", "Uncial Antiqua", "Metamorphous"),
                E("Videojuegos", "Plataformas",    TipoPatron.Cuadros,   "42A5F5", "90CAF9", "E53935", "FFFFFF", "E53935", "FFFFFF", "0D47A1", "Luckiest Guy", "Press Start 2P", "Press Start 2P"),
                E("Videojuegos", "Battle royale",  TipoPatron.Diagonal,  "7E57C2", "FFCA28", "FFCA28", "FFCA28", "4527A0", "FFFFFF", "311B92", "Luckiest Guy", "Bebas Neue", "Luckiest Guy"),
                E("Videojuegos", "Cubos",          TipoPatron.Pixeles,   "558B2F", "795548", "8D6E63", "FFFFFF", "33691E", "FFFFFF", "1B5E20", "Silkscreen", "VT323", "Silkscreen"),
                E("Videojuegos", "Esports",        TipoPatron.Diagonal,  "111111", "00E5FF", "00E5FF", "00E5FF", "111111", "FFFFFF", "000000", "Russo One", "Teko", "Teko"),
                E("Retro", "Vaporwave",            TipoPatron.Cuadricula,"FF71CE", "01CDFE", "B967FF", "05FFA1", "2D0B3F", "FFFFFF", "B967FF", "Monoton", "Righteous", "Righteous"),
                E("Retro", "Años 50",              TipoPatron.Lunares,   "4DD0E1", "FFFFFF", "E91E63", "FFFFFF", "E91E63", "FFFFFF", "AD1457", "Pacifico", "Lobster", "Lobster"),
                E("Retro", "Disco 70s",            TipoPatron.Rayos,     "6D4C41", "FF8F00", "FFD54F", "FFD54F", "4E342E", "FFE0B2", "3E2723", "Shrikhand", "Bungee", "Bungee"),
                E("Cartoon", "Fondo marino",       TipoPatron.Burbujas,  "4FC3F7", "E1F5FE", "FFEB3B", "FFEB3B", "0277BD", "FFFFFF", "01579B", "Chewy", "Luckiest Guy", "Chewy"),
                E("Cartoon", "Cartoon 90s",        TipoPatron.Confeti,   "7C4DFF", "FFEB3B", "00E676", "00E676", "311B92", "FFFFFF", "311B92", "Knewave", "Bungee", "Bungee"),
                E("Música", "K-pop",               TipoPatron.Degradado, "F48FB1", "CE93D8", "FFFFFF", "FFFFFF", "AD1457", "FFFFFF", "AD1457", "Montserrat", "Montserrat", "Montserrat"),
                E("Música", "Urbano",              TipoPatron.Diagonal,  "212121", "FFD600", "FFD600", "FFD600", "212121", "FFFFFF", "000000", "Bebas Neue", "Anton", "Anton"),
                E("Música", "Mariachi",            TipoPatron.Confeti,   "C62828", "FFD600", "1B5E20", "FFFFFF", "C62828", "FFFFFF", "1B5E20", "Rye", "Ultra", "Rye"),
                E("Deportes", "Fútbol",            TipoPatron.Hexagonos, "2E7D32", "43A047", "FFFFFF", "FFFFFF", "1B5E20", "FFFFFF", "000000", "Graduate", "Teko", "Teko"),
                E("Deportes", "Lucha libre",       TipoPatron.Rayos,     "FFD600", "FF6D00", "D50000", "D50000", "FFFFFF", "D50000", "FFFFFF", "Bowlby One", "Bangers", "Bowlby One"),
                E("Festivo", "Día de muertos",     TipoPatron.Confeti,   "6A1B9A", "FF6D00", "FF4081", "FFFFFF", "6A1B9A", "FFEB3B", "4A148C", "Shrikhand", "Rye", "Rye"),
                E("Festivo", "San Valentín",       TipoPatron.Petalos,   "F06292", "FFFFFF", "C2185B", "FFFFFF", "C2185B", "FFFFFF", "880E4F", "Pacifico", "Fredoka", "Fredoka"),
                E("Festivo", "Pascua",             TipoPatron.Lunares,   "C5E1A5", "FFF59D", "7E57C2", "FFFFFF", "7E57C2", "FFFFFF", "4A148C", "Sniglet", "Fredoka", "Fredoka"),
                E("Especial", "Holográfico",       TipoPatron.Degradado, "84FFFF", "EA80FC", "7C4DFF", "FFFFFF", "6200EA", "6200EA", "FFFFFF", "Russo One", "Michroma", "Russo One"),
                E("Especial", "Diamante",          TipoPatron.Hexagonos, "E0F7FA", "FFFFFF", "00ACC1", "FFFFFF", "006064", "006064", "FFFFFF", "Cinzel Decorative", "Cinzel", "Cinzel"),
                // Nuevos estilos Edición Pro con efectos avanzados de texto activados
                EP("Edición Pro", "Neón Nocturno",     TipoPatron.Cuadricula, "09021C", "FF2BD6", "00F0FF", "11062E", "00F0FF", "FF2BD6", "000000", "Orbitron", "Audiowide", "Orbitron", CajasPop.EfectoTexto.Neon, CajasPop.EfectoTexto.Neon),
                EP("Edición Pro", "Pulso Láser",       TipoPatron.Circuito,   "071A12", "00E676", "00E676", "0B1F16", "76FF03", "B9F6CA", "000000", "Oxanium", "Chakra Petch", "Oxanium", CajasPop.EfectoTexto.Neon, CajasPop.EfectoTexto.Contorno),
                EP("Edición Pro", "Atardecer Arcade",  TipoPatron.Cuadricula, "1E052B", "FF4081", "FFD319", "12031C", "FF4081", "FF71CE", "12031C", "Monoton", "Righteous", "Righteous", CajasPop.EfectoTexto.Neon, CajasPop.EfectoTexto.Degradado),
                EP("Edición Pro", "Cromo Imperial",    TipoPatron.Degradado,  "263238", "607D8B", "ECEFF1", "111619", "CFD8DC", "ECEFF1", "000000", "Russo One", "Michroma", "Russo One", CajasPop.EfectoTexto.Metalico, CajasPop.EfectoTexto.Metalico),
                EP("Edición Pro", "Oro Real",          TipoPatron.Rayos,      "2B1B12", "4E342E", "FFD54F", "1C100B", "FFD54F", "FFE082", "000000", "Cinzel Decorative", "Cinzel", "Cinzel", CajasPop.EfectoTexto.Metalico, CajasPop.EfectoTexto.Metalico),
                EP("Edición Pro", "Acero Legendario",  TipoPatron.Hexagonos,  "121C2D", "283E5E", "90CAF9", "0B111C", "B0BEC5", "E3F2FD", "0D47A1", "Cinzel Decorative", "Bebas Neue", "Cinzel", CajasPop.EfectoTexto.Metalico, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Bronce Ancestral",  TipoPatron.Llamas,     "2A0B08", "8D2A15", "FFAB91", "1A0604", "FF8A65", "FFCCBC", "000000", "MedievalSharp", "Uncial Antiqua", "MedievalSharp", CajasPop.EfectoTexto.Metalico, CajasPop.EfectoTexto.Metalico),
                EP("Edición Pro", "Impacto Cómic",     TipoPatron.Semitono,   "FFD600", "E53935", "1565C0", "FFFFFF", "E53935", "FFFFFF", "111111", "Bangers", "Bangers", "Bangers", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Furia Shonen",      TipoPatron.Velocidad,  "FF6D00", "FFE082", "1A1A1A", "1A1A1A", "FFD600", "FFFFFF", "D50000", "Bangers", "Dela Gothic One", "Bangers", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Poder Dorado",      TipoPatron.Velocidad,  "FFC107", "FFF8E1", "1A1A1A", "1A1A1A", "FFEB3B", "FFFFFF", "B71C1C", "Luckiest Guy", "Dela Gothic One", "Bangers", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Arena Campeón",     TipoPatron.Rayos,      "D50000", "FF6D00", "FFD600", "FFFFFF", "D50000", "FFD600", "111111", "Bowlby One", "Bangers", "Bowlby One", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Píxel Retro",       TipoPatron.Pixeles,    "1E56E8", "64B5F6", "FFEB3B", "FFEB3B", "E53935", "FFFFFF", "0D47A1", "Press Start 2P", "Press Start 2P", "Press Start 2P", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Prisma Pastel",     TipoPatron.Degradado,  "84FFFF", "EA80FC", "6200EA", "FFFFFF", "00B8D4", "FF4081", "311B92", "Fredoka", "Montserrat", "Fredoka", CajasPop.EfectoTexto.Degradado, CajasPop.EfectoTexto.Degradado),
                EP("Edición Pro", "Nebulosa Cósmica",  TipoPatron.Estrellas,  "090E29", "FFFFFF", "00E5FF", "121842", "EA80FC", "84FFFF", "311B92", "Russo One", "Michroma", "Russo One", CajasPop.EfectoTexto.Degradado, CajasPop.EfectoTexto.Neon),
                EP("Edición Pro", "Llama Carmesí",     TipoPatron.Llamas,     "1A0000", "9A0007", "FFAB00", "140202", "FF1744", "FF5252", "000000", "Creepster", "Nosifer", "Creepster", CajasPop.EfectoTexto.Degradado, CajasPop.EfectoTexto.Sombra3D),
                EP("Edición Pro", "Olas del Mar",      TipoPatron.Ondas,      "01579B", "4FC3F7", "FFD600", "FFFFFF", "0277BD", "FFFFFF", "002F6C", "Luckiest Guy", "Bangers", "Luckiest Guy", CajasPop.EfectoTexto.Sombra3D, CajasPop.EfectoTexto.Degradado),
            });
            string[] conEfecto = { "Shonen explosivo", "Cómic clásico", "Arácnido", "Caricatura alegre", "Manga blanco y negro", "Patriota", "Sangriento",
                                   "Saiyajin dorado", "Pirata del mar", "Gigante verde", "Lucha libre", "Monstruos de bolsillo", "Fondo marino" };
            foreach (Estilo e in Predeterminados)
            {
                e.EfectoTexto = conEfecto.Contains(e.Nombre);
                if (e.Patron == TipoPatron.Degradado) e.IntensidadPatron = 1f;
                if (e.Categoria == "Custom") e.Solapas = Color.White.ToArgb();
            }
        }

        public Color CFondo { get { return Color.FromArgb(Fondo); } set { Fondo = value.ToArgb(); } }
        public Color CPatron { get { return Color.FromArgb(ColPatron); } set { ColPatron = value.ToArgb(); } }
        public Color CAcento { get { return Color.FromArgb(Acento); } set { Acento = value.ToArgb(); } }
        public Color CBanda { get { return Color.FromArgb(Banda); } set { Banda = value.ToArgb(); } }
        public Color CTextoNombre { get { return Color.FromArgb(TextoNombre); } set { TextoNombre = value.ToArgb(); } }
        public Color CTextoFranquicia { get { return Color.FromArgb(TextoFranquicia); } set { TextoFranquicia = value.ToArgb(); } }
        public Color CContorno { get { return Color.FromArgb(Contorno); } set { Contorno = value.ToArgb(); } }
        public Color CSolapas { get { return Color.FromArgb(Solapas); } set { Solapas = value.ToArgb(); } }

        public Estilo Clonar() { return (Estilo)MemberwiseClone(); }

        static int H(string hex) { return Color.FromArgb(255, ColorTranslator.FromHtml("#" + hex)).ToArgb(); }

        static Estilo E(string cat, string nombre, TipoPatron p, string fondo, string patron, string acento, string banda,
                        string txtNombre, string txtFranq, string contorno, string fNombre, string fFranq, string fNum)
        {
            Estilo e = new Estilo();
            e.Categoria = cat; e.Nombre = nombre; e.Patron = p;
            e.Fondo = H(fondo); e.ColPatron = H(patron); e.Acento = H(acento); e.Banda = H(banda);
            e.TextoNombre = H(txtNombre); e.TextoFranquicia = H(txtFranq); e.Contorno = H(contorno);
            Color f = Color.FromArgb(e.Fondo);
            e.Solapas = Color.FromArgb(255, (int)(f.R * 0.8), (int)(f.G * 0.8), (int)(f.B * 0.8)).ToArgb();
            e.FuenteNombre = fNombre; e.FuenteFranquicia = fFranq; e.FuenteNumero = fNum; e.FuenteInsignia = "Lilita One";
            return e;
        }

        static Estilo EP(string cat, string nombre, TipoPatron p, string fondo, string patron, string acento, string banda,
                         string txtNombre, string txtFranq, string contorno, string fNombre, string fFranq, string fNum,
                         CajasPop.EfectoTexto efNombre, CajasPop.EfectoTexto efFranq)
        {
            Estilo e = E(cat, nombre, p, fondo, patron, acento, banda, txtNombre, txtFranq, contorno, fNombre, fFranq, fNum);
            e.EfectoNombre = efNombre;
            e.EfectoFranquicia = efFranq;
            e.EfectoTexto = true;
            return e;
        }

        public static readonly List<Estilo> Predeterminados = new List<Estilo>
        {
            E("Clásico", "Clásico azul",       TipoPatron.Degradado, "1B4F9C", "0E2F66", "111111", "FFFFFF", "111111", "FFFFFF", "111111", "Lilita One", "Oswald", "Oswald"),
            E("Clásico", "Clásico negro",      TipoPatron.Rayos,     "1A1A1A", "2B2B2B", "E8C547", "FFFFFF", "111111", "FFFFFF", "000000", "Lilita One", "Bebas Neue", "Oswald"),
            E("Clásico", "Clásico rojo",       TipoPatron.Rayos,     "C8102E", "A00C24", "111111", "FFFFFF", "111111", "FFFFFF", "111111", "Titan One", "Anton", "Oswald"),
            E("Clásico", "Blanco minimal",     TipoPatron.Solido,    "F4F4F4", "E0E0E0", "111111", "111111", "FFFFFF", "111111", "FFFFFF", "Fredoka", "Montserrat", "Oswald"),
            E("Anime", "Shonen explosivo",     TipoPatron.Velocidad, "FF7A00", "FFD23F", "1B1B1B", "FFFFFF", "1B1B1B", "FFFFFF", "1B1B1B", "Bangers", "Dela Gothic One", "Bangers"),
            E("Anime", "Sakura pastel",        TipoPatron.Petalos,   "FFC8DD", "FFFFFF", "D6336C", "FFFFFF", "D6336C", "7A1E48", "FFFFFF", "Mochiy Pop One", "Kosugi Maru", "Mochiy Pop One"),
            E("Anime", "Mecha piloto",         TipoPatron.Hexagonos, "2B3A55", "3E5379", "F2A900", "F2A900", "111111", "FFFFFF", "111111", "Zen Dots", "Orbitron", "Zen Dots"),
            E("Anime", "Ninja nocturno",       TipoPatron.Ondas,     "16123A", "2C2470", "FF5D2A", "FF5D2A", "FFFFFF", "FFFFFF", "111111", "Reggae One", "Dela Gothic One", "Reggae One"),
            E("Anime", "Manga blanco y negro", TipoPatron.Semitono,  "FFFFFF", "1A1A1A", "1A1A1A", "1A1A1A", "FFFFFF", "1A1A1A", "FFFFFF", "Rampart One", "Dela Gothic One", "Bangers"),
            E("Anime", "Chica mágica",         TipoPatron.Estrellas, "B388FF", "FFF59D", "FF4FA3", "FFFFFF", "FF4FA3", "FFFFFF", "6A1B9A", "Hachi Maru Pop", "Mochiy Pop One", "Mochiy Pop One"),
            E("Anime", "Espíritu demonio",     TipoPatron.Llamas,    "2D0B3D", "8E24AA", "00E5FF", "00E5FF", "111111", "FFFFFF", "111111", "Potta One", "Train One", "Potta One"),
            E("Ciencia ficción", "Neón cyberpunk",  TipoPatron.Cuadricula, "0B0221", "FF2BD6", "00F0FF", "00F0FF", "0B0221", "00F0FF", "FF2BD6", "Orbitron", "Audiowide", "Orbitron"),
            E("Ciencia ficción", "Galaxia",         TipoPatron.Estrellas,  "0A0F2C", "FFFFFF", "7C4DFF", "FFFFFF", "0A0F2C", "FFFFFF", "7C4DFF", "Russo One", "Michroma", "Russo One"),
            E("Ciencia ficción", "Imperio espacial",TipoPatron.Rayas,      "1C1C1C", "2A2A2A", "D50000", "D50000", "FFFFFF", "FFFFFF", "000000", "Michroma", "Exo 2", "Michroma"),
            E("Ciencia ficción", "Circuito verde",  TipoPatron.Circuito,   "03200F", "00C853", "00E676", "00E676", "03200F", "B9F6CA", "000000", "Oxanium", "Chakra Petch", "Oxanium"),
            E("Ciencia ficción", "Retro futuro",    TipoPatron.Rayos,      "FF6F00", "FFA000", "263238", "263238", "FFFFFF", "263238", "FFFFFF", "Audiowide", "Syncopate", "Audiowide"),
            E("Superhéroes", "Cómic clásico",  TipoPatron.Semitono, "FFD600", "E53935", "1565C0", "FFFFFF", "1565C0", "D32F2F", "111111", "Bangers", "Bangers", "Bangers"),
            E("Superhéroes", "Héroe oscuro",   TipoPatron.Rayas,    "212121", "303030", "FFC107", "FFC107", "111111", "FFC107", "000000", "Anton", "Bebas Neue", "Anton"),
            E("Superhéroes", "Patriota",       TipoPatron.Estrellas,"0D47A1", "FFFFFF", "C62828", "FFFFFF", "C62828", "FFFFFF", "0D47A1", "Luckiest Guy", "Anton", "Luckiest Guy"),
            E("Superhéroes", "Arácnido",       TipoPatron.Telarana, "C62828", "1A237E", "111111", "FFFFFF", "C62828", "FFFFFF", "111111", "Bangers", "Anton", "Bangers"),
            E("Terror", "Sangriento",          TipoPatron.Llamas,   "1A0000", "8B0000", "FF1744", "000000", "FF1744", "FF1744", "000000", "Creepster", "Nosifer", "Creepster"),
            E("Terror", "Casa embrujada",      TipoPatron.Telarana, "1B1B2F", "5C5C8A", "B2FF59", "000000", "B2FF59", "B2FF59", "000000", "Butcherman", "Eater", "Creepster"),
            E("Terror", "Slasher 80s",         TipoPatron.Rayas,    "0D0D0D", "1F1F1F", "E53935", "E53935", "FFFFFF", "E53935", "000000", "Metal Mania", "Metal Mania", "Creepster"),
            E("Fantasía", "Reino dorado",      TipoPatron.Rayos,    "3E2723", "5D4037", "FFD54F", "FFD54F", "3E2723", "FFD54F", "000000", "Cinzel Decorative", "Cinzel", "Cinzel"),
            E("Fantasía", "Bosque élfico",     TipoPatron.Ondas,    "1B5E20", "2E7D32", "C5E1A5", "F1F8E9", "1B5E20", "F1F8E9", "000000", "Almendra", "Cinzel", "Cinzel"),
            E("Fantasía", "Dragones",          TipoPatron.Llamas,   "4A0E0E", "BF360C", "FFB300", "FFB300", "4A0E0E", "FFE082", "000000", "MedievalSharp", "Uncial Antiqua", "MedievalSharp"),
            E("Fantasía", "Magia oscura",      TipoPatron.Estrellas,"1A0033", "B388FF", "B388FF", "B388FF", "1A0033", "E1BEE7", "000000", "Pirata One", "Cinzel", "Cinzel"),
            E("Videojuegos", "Pixel 8 bits",   TipoPatron.Pixeles,  "2962FF", "448AFF", "FFEB3B", "FFEB3B", "111111", "FFFFFF", "111111", "Press Start 2P", "Press Start 2P", "Press Start 2P"),
            E("Videojuegos", "Arcade neón",    TipoPatron.Cuadricula,"12002B","00E5FF", "FFEA00", "FFEA00", "12002B", "FFEA00", "FF00C8", "Monoton", "Righteous", "Righteous"),
            E("Videojuegos", "Militar táctico",TipoPatron.Hexagonos,"33402A", "4B5D3B", "C0CA33", "C0CA33", "111111", "FFFFFF", "000000", "Black Ops One", "Black Ops One", "Black Ops One"),
            E("Retro", "Synthwave 80s",        TipoPatron.Cuadricula,"2B0B3F","FF6EC7", "FFD319", "FF6EC7", "FFFFFF", "FFD319", "2B0B3F", "Faster One", "Righteous", "Righteous"),
            E("Retro", "Western",              TipoPatron.Rayos,    "C17A3A", "D9944F", "3E2414", "F3E0C1", "3E2414", "3E2414", "F3E0C1", "Rye", "Ultra", "Rye"),
            E("Cartoon", "Caricatura alegre",  TipoPatron.Burbujas, "00B8D4", "84FFFF", "FF4081", "FFFFFF", "FF4081", "FFFFFF", "0D47A1", "Luckiest Guy", "Chewy", "Luckiest Guy"),
            E("Cartoon", "Princesa mágica",    TipoPatron.Estrellas,"F8BBD0", "FFFFFF", "AD1457", "FFFFFF", "AD1457", "AD1457", "FFFFFF", "Pacifico", "Fredoka", "Fredoka"),
            E("Cartoon", "Dulces",             TipoPatron.Rayas,    "FF80AB", "FFFFFF", "7C4DFF", "FFFFFF", "7C4DFF", "FFFFFF", "7C4DFF", "Chewy", "Sniglet", "Chewy"),
            E("Música", "Rock metal",          TipoPatron.Llamas,   "0D0D0D", "FF6D00", "FF6D00", "FF6D00", "0D0D0D", "FFFFFF", "000000", "Metal Mania", "New Rocker", "Metal Mania"),
            E("Música", "Pop star",            TipoPatron.Rayos,    "E040FB", "F48FB1", "FFFFFF", "FFFFFF", "AA00FF", "FFFFFF", "AA00FF", "Shrikhand", "Montserrat", "Fredoka"),
            E("Deportes", "Estadio",           TipoPatron.Rayas,    "1B5E20", "2E7D32", "FFFFFF", "FFFFFF", "1B5E20", "FFFFFF", "000000", "Graduate", "Teko", "Teko"),
            E("Deportes", "Baloncesto",        TipoPatron.Ondas,    "E65100", "F57C00", "111111", "111111", "FFFFFF", "FFFFFF", "000000", "Bebas Neue", "Teko", "Teko"),
            E("Películas", "Cine clásico",     TipoPatron.Rayos,    "000000", "1C1C1C", "D4AF37", "D4AF37", "000000", "D4AF37", "000000", "Abril Fatface", "Bebas Neue", "Bebas Neue"),
            E("Películas", "Animación 3D",     TipoPatron.Degradado,"29B6F6", "0277BD", "FFEB3B", "FFFFFF", "0277BD", "FFFFFF", "01579B", "Fredoka", "Baloo 2", "Fredoka"),
            E("Festivo", "Halloween",          TipoPatron.Telarana, "FF6F00", "1A1A1A", "1A1A1A", "1A1A1A", "FF9800", "1A1A1A", "FF9800", "Creepster", "Griffy", "Creepster"),
            E("Festivo", "Navidad",            TipoPatron.Estrellas,"B71C1C", "FFFFFF", "1B5E20", "FFFFFF", "B71C1C", "FFFFFF", "1B5E20", "Lobster", "Lobster", "Lobster"),
            E("Especial", "Brilla en la oscuridad", TipoPatron.Burbujas, "0F2A0F", "76FF03", "76FF03", "76FF03", "0F2A0F", "CCFF90", "000000", "Rubik Wet Paint", "Righteous", "Righteous"),
            E("Especial", "Metálico cromado",  TipoPatron.Degradado,"B0BEC5", "37474F", "263238", "263238", "ECEFF1", "263238", "ECEFF1", "Russo One", "Michroma", "Russo One"),
            E("Especial", "Oro exclusivo",     TipoPatron.Degradado,"F9D976", "B8860B", "3E2723", "3E2723", "F9D976", "3E2723", "F9D976", "Cinzel Decorative", "Cinzel", "Cinzel"),
        };
    }

    // ---------------- Ajuste de una capa (elemento de la caja) ----------------
    [DataContract]
    public class AjusteCapa
    {
        [DataMember] public bool Visible = true;
        [DataMember] public float X, Y;          // desplazamiento en mm
        [DataMember] public float Escala = 1f;
        [DataMember] public string Fuente;       // letra propia de este elemento (null = la general)
        [OnDeserializing] void Def(StreamingContext c) { Visible = true; Escala = 1f; }

        /// Elementos que llevan texto (se les puede poner una letra propia)
        public static bool EsTexto(string id)
        {
            return id != null && (id.EndsWith(".nombre") || id.EndsWith(".nombre2") || id.EndsWith(".franquicia") || id.EndsWith(".numero") || id.EndsWith(".insignia") || id == "b.contenido");
        }

        public static readonly string[,] Lista =
        {
            { "f.franquicia", "Frente", "Franquicia / título" }, { "f.nombre", "Frente", "Nombre del personaje" },
            { "f.insignia", "Frente", "Insignia" }, { "f.numero", "Frente", "Número" },
            { "f.personaje", "Frente", "Personaje en la ventana" }, { "f.impreso", "Frente", "Personaje impreso" },
            { "f.sticker", "Frente", "Sticker" },
            { "f.nombre2", "Frente", "Nombre (2ª figura)" }, { "f.personaje2", "Frente", "Personaje 2 en la ventana" },
            { "c.franquicia", "Colgador", "Franquicia / título" }, { "c.insignia", "Colgador", "Insignia" }, { "c.numero", "Colgador", "Número" },
            { "l.personaje", "Lados", "Personaje" }, { "l.nombre", "Lados", "Nombre" },
            { "l.numero", "Lados", "Número" }, { "l.insignia", "Lados", "Insignia" },
            { "t.franquicia", "Trasera", "Franquicia / título" }, { "t.nombre", "Trasera", "Nombre" },
            { "t.insignia", "Trasera", "Insignia" }, { "t.imagen", "Trasera", "Imagen" },
            { "t.descripcion", "Trasera", "Descripción" }, { "t.coleccion", "Trasera", "Colecciónalos todos" },
            { "t.advertencia", "Trasera", "Advertencia" }, { "t.barras", "Trasera", "Código de barras" },
            { "a.personaje", "Tapa", "Personaje asomado" }, { "a.franquicia", "Tapa", "Franquicia / título" },
            { "a.insignia", "Tapa", "Insignia" }, { "b.contenido", "Fondo", "Texto o personaje" },
        };

        public static string Nombre(string id)
        {
            for (int i = 0; i < Lista.GetLength(0); i++) if (Lista[i, 0] == id) return Lista[i, 1] + " · " + Lista[i, 2];
            return id;
        }
    }

    // ---------------- Fila del modo lote ----------------
    [DataContract]
    public class FilaLote
    {
        [DataMember] public string Nombre = "";
        [DataMember] public string Franquicia = "";
        [DataMember] public string Numero = "";
        [DataMember] public string Subtitulo = "";
        [DataMember] public string Imagen = "";
        public byte[] ImagenBytes;
        [DataMember] public string ImagenB64 { get { return ImagenBytes == null ? null : Convert.ToBase64String(ImagenBytes); } set { ImagenBytes = string.IsNullOrEmpty(value) ? null : Convert.FromBase64String(value); } }
    }

    // ---------------- Diseño completo ----------------
    [DataContract]
    public class Diseno
    {
        [DataMember] public string Nombre;
        [DataMember] public string Franquicia;
        [DataMember] public string Numero;
        [DataMember] public string Subtitulo;
        [DataMember] public string Insignia;
        [DataMember] public bool MostrarSticker;
        [DataMember] public string Sticker;
        [DataMember] public int ColorSticker;
        [DataMember] public string Descripcion;
        [DataMember] public string TextoInferior;
        [DataMember] public bool MostrarCodigoBarras;
        [DataMember] public string CodigoBarrasTexto;
        [DataMember] public bool UsarQR;
        [DataMember] public string TextoQR;

        [DataMember] public Estilo Estilo;
        [DataMember] public string TipoCajaNombre;
        [DataMember] public float AnchoMm, AltoMm, FondoMm;
        [DataMember] public float VentArriba, VentAbajo, VentLados;
        [DataMember] public FormaVentana Ventana;
        [DataMember] public bool VentanaSuperior;
        [DataMember] public float SangradoMm;
        [DataMember] public float PegadoMm;    // 0 = automático
        [DataMember] public float LenguetaMm;  // 0 = automático
        [DataMember] public string Unidad;

        [DataMember] public float PersonajeEscala;
        [DataMember] public float PersonajeY;
        [DataMember] public bool PersonajeEnLados;
        [DataMember] public bool PersonajeEnVentana;
        [DataMember] public bool MostrarDescripcionTrasera;
        [DataMember] public bool CuadroImagenTrasera;

        [DataMember] public List<FilaLote> Lote;

        // ventana a un lado
        [DataMember] public PosVentana VentanaPos;
        [DataMember] public float VentanaEnvuelve;     // fracción del lado que ocupa la ventana
        [DataMember] public bool PersonajeImpreso;     // personaje impreso junto a la ventana
        // sticker
        [DataMember] public FormaSticker StickerForma;
        [DataMember] public PosSticker StickerPos;
        [DataMember] public float StickerTam;
        [DataMember] public string Sticker2;
        [DataMember] public int ColorTextoSticker;
        // extras
        [DataMember] public EstiloLado Lado;
        [DataMember] public bool TapaPersonaje, FondoPersonaje, ColeccionTrasera, IconoAdvertencia;
        [DataMember] public float TamNombre, TamFranquicia;
        // personaje con borde blanco tipo sticker
        [DataMember] public bool BordeBlanco;
        [DataMember] public float BordeGrosor;      // fracción del tamaño de la imagen
        [DataMember] public float StickerPjCm;       // alto del sticker del personaje
        [DataMember] public Dictionary<string, AjusteCapa> Capas;
        // cajas especiales
        [DataMember] public Producto Producto;
        [DataMember] public bool Colgador;
        [DataMember] public string Nombre2;
        public byte[] ImgPersonaje2;
        [DataMember] public string ImgPersonaje2B64 { get { return B(ImgPersonaje2); } set { ImgPersonaje2 = U(value); } }
        // fondo distinto por panel
        public byte[] ImgFondoFrente, ImgFondoLados, ImgFondoTrasera, ImgFondoTapas;
        [DataMember] public string ImgFondoFrenteB64 { get { return B(ImgFondoFrente); } set { ImgFondoFrente = U(value); } }
        [DataMember] public string ImgFondoLadosB64 { get { return B(ImgFondoLados); } set { ImgFondoLados = U(value); } }
        [DataMember] public string ImgFondoTraseraB64 { get { return B(ImgFondoTrasera); } set { ImgFondoTrasera = U(value); } }
        [DataMember] public string ImgFondoTapasB64 { get { return B(ImgFondoTapas); } set { ImgFondoTapas = U(value); } }
        // textos e imágenes libres
        [DataMember] public List<ElementoLibre> Libres;
        // diseño del número
        [DataMember] public FormaNumero NumForma;
        [DataMember] public int NumFondo, NumTexto, NumBorde;
        [DataMember] public float NumGrosor, NumTam;
        [DataMember] public string NumPrefijo;
        [DataMember] public bool NumLadosCirculo;   // en los lados con nombre vertical, usar círculo (como las originales)
        /// solo al imprimir en 2 mitades: un guardapolvo por tapa (el que sobra no cabe en la hoja)
        public bool GuardapolvoSimple;
        /// el fondo de la caja sale como pieza separada que se pega por dentro
        [DataMember] public bool FondoAparte;
        /// base interna con hueco que sujeta al muñeco
        [DataMember] public bool BaseSujetadora;
        /// diámetro / ancho del hueco de la base del muñeco (mm); 0 = automático
        [DataMember] public float BaseMunecoMm;
        [DataMember] public FormaHuecoBase BaseForma;
        [DataMember] public float BaseLargoMm;
        [DataMember] public bool BaseDecorada;

        public AjusteCapa Ajuste(string id)
        {
            AjusteCapa a;
            if (!Capas.TryGetValue(id, out a)) { a = new AjusteCapa(); Capas[id] = a; }
            return a;
        }

        public byte[] ImgPersonaje, ImgLateral, ImgTrasera, ImgLogo, ImgFondo, ImgEscenarioBase;
        [DataMember] public string ImgPersonajeB64 { get { return B(ImgPersonaje); } set { ImgPersonaje = U(value); } }
        [DataMember] public string ImgLateralB64 { get { return B(ImgLateral); } set { ImgLateral = U(value); } }
        [DataMember] public string ImgTraseraB64 { get { return B(ImgTrasera); } set { ImgTrasera = U(value); } }
        [DataMember] public string ImgLogoB64 { get { return B(ImgLogo); } set { ImgLogo = U(value); } }
        [DataMember] public string ImgFondoB64 { get { return B(ImgFondo); } set { ImgFondo = U(value); } }
        [DataMember] public string ImgEscenarioBaseB64 { get { return B(ImgEscenarioBase); } set { ImgEscenarioBase = U(value); } }
        static string B(byte[] b) { return b == null ? null : Convert.ToBase64String(b); }
        static byte[] U(string s) { return string.IsNullOrEmpty(s) ? null : Convert.FromBase64String(s); }

        public Diseno() { PorDefecto(); }

        [OnDeserializing]
        void AlDeserializar(StreamingContext c) { PorDefecto(); }

        void PorDefecto()
        {
            Nombre = "TU PERSONAJE"; Franquicia = "MI FRANQUICIA"; Numero = "01"; Subtitulo = "Figura de vinilo";
            Insignia = "VINYL!"; MostrarSticker = false; Sticker = "EXCLUSIVO";
            ColorSticker = Color.FromArgb(255, 255, 214, 0).ToArgb();
            Descripcion = "Escribe aquí la historia o descripción de tu personaje. Este texto aparece en la parte trasera de la caja.";
            TextoInferior = "Caja personalizada - hecha a mano";
            MostrarCodigoBarras = true; CodigoBarrasTexto = ""; UsarQR = false; TextoQR = "";
            Estilo = Estilo.Predeterminados[0].Clonar();
            AplicarTipoCaja(TipoCaja.Predeterminadas.FirstOrDefault(x => x.Nombre.Contains("compacta")) ?? TipoCaja.Predeterminadas[0]);
            Ventana = FormaVentana.Redondeada; VentanaSuperior = false;
            SangradoMm = 3f; PegadoMm = 0; LenguetaMm = 0; Unidad = "cm";
            VentanaPos = PosVentana.Centro; VentanaEnvuelve = 0.55f; PersonajeImpreso = true;
            StickerForma = FormaSticker.Circulo; StickerPos = PosSticker.AbajoDerecha; StickerTam = 1f; Sticker2 = "";
            ColorTextoSticker = Color.FromArgb(255, 20, 20, 20).ToArgb();
            Lado = EstiloLado.Personaje; TapaPersonaje = true; FondoPersonaje = false; ColeccionTrasera = false; IconoAdvertencia = true;
            TamNombre = 1f; TamFranquicia = 1f;
            BordeBlanco = false; BordeGrosor = 0.03f; StickerPjCm = 7f;
            Capas = new Dictionary<string, AjusteCapa>();
            Producto = Producto.Caja; Colgador = false; Nombre2 = "SEGUNDO PERSONAJE";
            Libres = new List<ElementoLibre>();
            NumForma = FormaNumero.Cuadro; NumFondo = Color.White.ToArgb(); NumTexto = Color.FromArgb(255, 18, 18, 20).ToArgb();
            NumBorde = Color.FromArgb(255, 18, 18, 20).ToArgb(); NumGrosor = 0; NumTam = 1f; NumPrefijo = ""; NumLadosCirculo = true;
            PersonajeEscala = 1f; PersonajeY = 0; PersonajeEnLados = true; PersonajeEnVentana = false;
            MostrarDescripcionTrasera = true; CuadroImagenTrasera = true;
            FondoAparte = true; BaseSujetadora = true; BaseMunecoMm = 0;
            BaseForma = FormaHuecoBase.Circulo; BaseLargoMm = 0; BaseDecorada = true;
            Lote = new List<FilaLote>();
        }

        public Diseno Clonar()
        {
            Diseno d = (Diseno)MemberwiseClone();
            d.Estilo = Estilo.Clonar();
            d.Lote = Lote.Select(f => new FilaLote { Nombre = f.Nombre, Franquicia = f.Franquicia, Numero = f.Numero, Subtitulo = f.Subtitulo, Imagen = f.Imagen, ImagenBytes = f.ImagenBytes }).ToList();
            d.Libres = (Libres ?? new List<ElementoLibre>()).Select(x => x.Clonar()).ToList();
            d.Capas = new Dictionary<string, AjusteCapa>();
            if (Capas != null)
                foreach (KeyValuePair<string, AjusteCapa> kv in Capas)
                    d.Capas[kv.Key] = new AjusteCapa { Visible = kv.Value.Visible, X = kv.Value.X, Y = kv.Value.Y, Escala = kv.Value.Escala, Fuente = kv.Value.Fuente };
            return d;
        }

        public void AplicarTipoCaja(TipoCaja t)
        {
            TipoCajaNombre = t.Nombre;
            Producto = t.Producto;
            Colgador = t.Colgador;
            if (t.Ventanas.HasValue) VentanaPos = t.Ventanas.Value;
            else if (VentanaPos == PosVentana.Doble) VentanaPos = PosVentana.Centro;
            AnchoMm = t.AnchoIn * 25.4f; AltoMm = t.AltoIn * 25.4f; FondoMm = t.FondoIn * 25.4f;
            VentArriba = t.VentArriba; VentAbajo = t.VentAbajo; VentLados = t.VentLados;
        }

        public void Guardar(string ruta)
        {
            DataContractJsonSerializer s = new DataContractJsonSerializer(typeof(Diseno));
            using (FileStream f = File.Create(ruta)) s.WriteObject(f, this);
        }

        public static Diseno Abrir(string ruta)
        {
            DataContractJsonSerializer s = new DataContractJsonSerializer(typeof(Diseno));
            using (FileStream f = File.OpenRead(ruta)) return (Diseno)s.ReadObject(f);
        }
    }
}
