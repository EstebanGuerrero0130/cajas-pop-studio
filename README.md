# Cajas Pop Studio 📦🎨

Herramienta de diseno, maquetacion y visualizacion 3D de cajas y empaques coleccionables para figuras estilo vinyl toy.

Permite disenar desde cero, previsualizar en 3D interactivo, exportar en alta resolucion y generar planos de impresion tanto en pliegos completos como en dos mitades para impresoras domesticas (hojas tamano Carta o A4).

---

## 🚀 Caracteristicas Principales

- **Multiples Formatos de Caja**:
  - Caja individual estandar.
  - Formato doble (dos figuras).
  - Formato blister coleccionable.
  - Cajas con colgador superior (hanger tab).
  - Medidas personalizadas adaptables a cualquier figura.

- **Ventanas y Troqueles Personalizados**:
  - Formas: rectangular, redondeada, biselada, arco, ovalo, hexagono, estrella y silueta personalizada.
  - Ventana frontal, lateral envolvente o doble ventana.

- **Visualizador 3D en Tiempo Real**:
  - Vista isometrica interactiva con sombreado e iluminacion.
  - Rotacion 360 grados y renderizado en alta resolucion.

- **Diseno y Tipografia**:
  - Mas de 100 familias tipograficas organizadas por categorias.
  - Efectos visuales de texto: contornos multicapa, degradados, neon, sombras 3D y acabados metalicos.
  - Tramas de fondo: semitonos de comic, rayos retro, gradientes, cuadriculas y patrones geometricos.
  - Elementos libres: agregado de logos, imagenes png con transparencia, textos secundarios y calcomanias.

- **Impresion Domestica y Profesional**:
  - **Modo 2 Mitades**: Dividido para imprimir en hojas de tamano Carta o A4 comunes, con pestana de union para ensamblado facil.
  - **Modo Pliego Completo**: Para impresion en formato tabloide o plotter.
  - **Exportacion Vectorial SVG**: Guias de corte y hendido compatibles con plotters de corte como Cricut y Silhouette Cameo.
  - Exportacion de alta resolucion en PDF, PNG y JPG.

- **Zero Dependencies**:
  - Compilacion nativa en C# con .NET Framework 4. No requiere instalar frameworks adicionales ni herramientas pesadas.

---

## 🛠️ Requisitos y Compilacion

### Requisitos
- Windows 10 o Windows 11 (64-bit o 32-bit).
- .NET Framework 4.0 o superior (incluido por defecto en Windows).

### Compilar desde Codigo Fuente
1. Clona este repositorio o descarga el codigo fuente.
2. Abre una terminal de PowerShell en la carpeta del proyecto.
3. Ejecuta el script de compilacion:
   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   ```
4. El ejecutable se generara en `dist\CajasPopStudio.exe`.

---

## 📁 Estructura del Proyecto

```text
├── build.ps1                  # Script de compilacion automatizada
├── src/                       # Codigo fuente en C#
│   ├── Contornos.cs           # Calculo de trazados y siluetas
│   ├── Controles.cs           # Componentes de interfaz de usuario
│   ├── Dibujo.cs              # Renderizado grafico y patrones GDI+
│   ├── Exportar.cs            # Modulos de exportacion a PDF, SVG e imagenes
│   ├── Modelos.cs             # Modelos de datos del diseno y parametros
│   ├── Render.cs              # Motor de renderizado 2D y composicion
│   ├── Usuario.cs             # Configuracion y estado del usuario
│   ├── Ventana.cs             # Ventana principal y gestion de eventos
│   └── Video.cs               # Grabacion y exportacion de turntable 360
├── tools/                     # Utilidades adicionales
│   ├── descargar_fuentes.ps1  # Descarga de fuentes de Google Fonts
│   └── icono-v2.ico           # Icono de la aplicacion
├── referencia-2-mitades/      # Ejemplos y plantillas de ensamble en 2 partes
└── dist/                      # Carpeta de salida del ejecutable y fuentes
```

---

## ✂️ Instrucciones de Armado (Modo 2 Mitades)

1. **Imprimir**: Exporta el diseno en modo "2 mitades" e imprime las 2 hojas en papel fotografico o cartulina sulfatada / opalina (250g a 300g recomendado).
2. **Cortar**: Corta por la linea perimetral exterior continua.
3. **Pliegues (Hendido)**: Marca suavemente las lineas discontinuas de dobladillo con un punzon o boligrafo sin tinta.
4. **Pegar el cuerpo**: Une la Mitad 1 con la Mitad 2 utilizando la pestana de empalme central con pegamento blanco o cinta doble faz.
5. **Colocar ventana**: Corta un pedazo de acetato transparente y pegalo en el interior de la ventana.
6. **Cerrar**: Dobla los lados, la tapa y la base para completar la caja.

---

## 📄 Licencia

Este proyecto esta disponible bajo la licencia MIT. Consulta el archivo `LICENSE` para mas detalles.
