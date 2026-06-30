# Chromecast Wireless Display for Windows

A native, user-friendly Windows desktop application built with .NET 8.0 (WPF) that projects any of your connected monitors as an additional wireless display over the network to a Chromecast, Android TV, or Google Cast-enabled device. This allows you to mirror or extend your screen to a TV, which Windows does not natively support.

## Features

- **Display Selection**: Enumerates all available hardware monitors and virtual displays in your system, showing their resolutions, so you can select exactly which display to cast.
- **Real-Time Projection**: Captures the selected screen in a loop (up to 20 frames per second) and streams it dynamically to the TV.
- **Lightweight local HTTP Server**: Starts a private, local network HTTP server that hosts the screen frames as an auto-refreshing HTML5 page, running natively inside the TV's browser context.
- **Volume & Mute Control**: Adjust the TV volume or mute/unmute the cast audio directly from your desktop.
- **Acrylic Dark Design**: Styled with a dark glassmorphic layout and clean vector icons.
- **Embedded Icons**: The application icon and taskbar icon are fully embedded and display natively.

## Requirements

- Windows 10 or Windows 11
- .NET 8.0 Desktop Runtime (or SDK if building from source)

## How to Build

A utility script `build.cmd` is included in the project directory.

1. Double-click `build.cmd`.
2. Choose from the two options:
   - **Option 1 (Clean Project)**: Deletes compiled assembly files, intermediate build data (`bin`, `obj`), and output files.
   - **Option 2 (Build Project)**: Restores packages, compiles resources, and publishes a self-contained, standalone executable `ChromecastManager.exe` inside the local `dist` folder.

All dependencies, including WPF, WinForms components, GDI+, and the .NET runtime, are compiled into this single executable. The application can be moved and run anywhere without external dependencies.

## Third-Party Libraries and Licenses

This project uses the following highly permissive MIT-licensed packages:

- **SharpCaster**: Handles Google Cast protocol discovery and communication. (MIT License)
- **System.Drawing.Common**: Handles GDI+ screen capture and image encoding. (MIT License)

See [LICENSE-3RD-PARTY.txt](LICENSE-3RD-PARTY.txt) for the full text of these licenses.
