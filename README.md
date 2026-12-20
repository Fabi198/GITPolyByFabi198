# GITPolyByFabi198

Aplicación de escritorio desarrollada en **WPF + .NET 8** orientada a la gestión, monitoreo y **automatización** del preparado de pedidos de Mercado Libre, con integración a Google Sheets, para el apartado de Flex, generación de etiquetas e impresion de las mismas y sincronización dinámica de datos.

**Todo lo que antes requeria 4 aplicaciones, 3 entornos y 2 sistemas, en 1 solo lugar.**

---

## 🚀 Características

* 📦 Gestión de órdenes
* 🔍 Búsqueda por ID y etiquetas
* 🗂️ Clasificación automática por categorías
* ⚡ Actualización dinámica en tiempo real
* 🖨️ Generación e impresión de etiquetas
* 🌐 Integración con Google Sheets
* 🔗 Automatización mediante WebView2
* 📱 Interfaz WPF moderna basada en MVVM

---

## 🧠 Tecnologías

* **C#**
* **.NET 8**
* **WPF**
* **MVVM**
* **CommunityToolkit.Mvvm**
* **Google Sheets API**
* **WebView2**
* **HtmlAgilityPack**
* **iText7**
* **PDFSharp**
* **PdfiumViewer**

---

## 📸 Screenshots

<p align="center">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Main_Screen.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Orders_Flex.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Orders_Shopify.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Orders_By_Article.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Orders_Dark_Mode.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Orders_7d.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/GIT+_History.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/GIT+_StockBySerial.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/GIT+_Main_Stock.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Config_Screen.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Config_Screen_Filters.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/Users_Screen.png" width="750">
  <img src="https://github.com/Fabi198/GITPolyByFabi198/blob/master/Images/New_Profile_Screen.png" width="750">
</p>

---

## 🏗️ Arquitectura

El proyecto sigue una estructura basada en **MVVM**, separando claramente:

* `Views` → Ventanas y componentes WPF
* `ViewModels` → Estado y lógica de presentación
* `Services` → Integraciones y lógica externa
* `Moldes` → Modelos de datos

Esto permite:

* mejor mantenimiento
* separación de responsabilidades
* escalabilidad
* optimización de rendimiento

---

## ⚙️ Instalación

### 1. Clonar repositorio

```bash
git clone <repo-url>
```

### 2. Restaurar dependencias

```bash
dotnet restore
```

### 3. Ejecutar proyecto

```bash
dotnet run
```

---

## 📡 Integraciones y librerias

La aplicación trabaja con múltiples servicios y herramientas externas:

* Google Sheets  by <a href="https://github.com/googleapis/google-api-dotnet-client">Google.Apis.Sheets</a>
* HTML by <a href="https://html-agility-pack.net/">HtmlAgilityPack</a>
* Recorte y generación de PDFs by <a href="https://docs.pdfsharp.net/">PdfSharp</a>
* Impresión de PDFs by <a href="https://github.com/Bluegrams/PdfiumViewer">PdfiumViewer</a>
* WebView2 by <a href="https://learn.microsoft.com/es-mx/microsoft-edge/webview2/landing/">Microsoft.Web.WebView2</a>
* Lector QR by <a href="https://github.com/micjahn/ZXing.Net"/>ZXing</a>
* Json by <a href="https://www.newtonsoft.com/json">Newtonsoft.Json</a>
* MVVM by <a href="https://github.com/CommunityToolkit/dotnet">CommunityToolkit.Mvvm</a>

---

## ⚡ Rendimiento

El proyecto incorpora optimizaciones para evitar cuellos de botella en búsquedas y sincronización:

* `Dictionary<string, OrdenModel>` para lookup rápido
* `HashSet<string>` para validaciones eficientes
* Reducción de búsquedas lineales repetidas
* Actualización dinámica de colecciones

También se contemplan restricciones de threading propias de WPF (`Dispatcher` + `ObservableCollection`).

---

## 🎯 Objetivo del Proyecto

Este proyecto fue desarrollado para:

* Centralizar el manejo operativo de órdenes
* Automatizar procesos repetitivos
* Mejorar tiempos de búsqueda y clasificación
* Experimentar con arquitecturas desktop modernas
* Integrar múltiples herramientas dentro de una sola aplicación

---

## 🧪 Mejoras implementadas

* ⚡ Optimización de búsquedas O(1)
* 🧠 Cacheo de órdenes por ID
* 🔄 Sincronización dinámica de datos
* 🗂️ Clasificación automática por categorías
* 🖨️ Sistema de impresión y etiquetas
* 📑 Manejo avanzado de PDFs
* 🌐 Integración con servicios externos

---

## 📫 Contacto

* GitHub: https://github.com/Fabi198

---

## 🧾 Licencia

Proyecto de uso privado / interno.
