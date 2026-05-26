# GITPolyByFabi198

Aplicación de escritorio desarrollada en **WPF + .NET 8** orientada a la gestión, monitoreo y automatización de órdenes técnicas/logísticas, con integración a Google Sheets, generación de etiquetas y sincronización dinámica de datos.

---

## 🚀 Características

* 📦 Gestión de órdenes abiertas y cerradas
* 🔍 Búsqueda por ID y etiquetas
* 🗂️ Clasificación automática por categorías
* ⚡ Actualización dinámica en tiempo real
* 🖨️ Generación e impresión de etiquetas
* 📄 Manejo y visualización de PDFs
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
  <img src="https://placehold.co/260x160?text=Orders+View" width="250">
  <img src="https://placehold.co/260x160?text=Categories" width="250">
  <img src="https://placehold.co/260x160?text=Configuration" width="250">
  <img src="https://placehold.co/260x160?text=Labels" width="250">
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

## 📡 Integraciones

La aplicación trabaja con múltiples servicios y herramientas externas:

* Google Sheets
* PDFs
* WebView2
* Generación de etiquetas
* QR / códigos de barras

---

## ⚡ Rendimiento

El proyecto incorpora optimizaciones para evitar cuellos de botella en búsquedas y sincronización:

* `Dictionary<string, OrdenModel>` para lookup rápido
* `HashSet<string>` para validaciones eficientes
* reducción de búsquedas lineales repetidas
* actualización dinámica de colecciones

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
