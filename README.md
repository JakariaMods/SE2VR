<img alt="Edited image of the Space Engineers 2 Astronaut wearing a Valve Index" src="https://github.com/user-attachments/assets/4fff1b19-1673-4456-91a8-e5a144050720" />

# SE2VR Plugin (VS4.1.1.97+)
This is a plugin that adds [OpenVR](https://github.com/ValveSoftware/openvr) support to [Space Engineers 2](https://store.steampowered.com/app/1133870/Space_Engineers_2/). This project aims to make the Space Engineers 2 survival experience playable from start to finish in VR.

https://www.youtube.com/watch?v=B1hnT4PmXbg

# Compiling:

**Requires [Space Engineers 2](https://store.steampowered.com/app/1133870/Space_Engineers_2/) and [.NET 9 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/9.0)**

**1.** Run **SetupRepository.bat** to create a symlink to the SE2 DLLs

**2.** Open the solution and build SE2VR in Release configuration (or run "dotnet build SE2VR.sln" in command prompt)

# Running/Installation:

**1.** Extract the .zip file into a folder of your choice

<img width="774" height="355" alt="image" src="https://github.com/user-attachments/assets/c0a0ab34-2143-4103-901e-e3388262cd73" />

**2.** Add the following launch argument to Space Engineers 2 with the correct path

-plugins:"C:/Path/To/SE2VR.dll"

<img width="1041" height="353" alt="image" src="https://github.com/user-attachments/assets/da3382ef-a9d2-4474-88bd-0c372b3cd2e8" />

**3.** Launch Space Engineers 2. Steam VR will open automatically

**Please note that this plugin does not auto-update, and is likely to break between updates.**

# Tested/Supported Headsets

* HTC Vive

* Oculus Quest

* Steam Frame

# Tested/Supported controllers

* Valve Index

* HTC Vive

* Oculus Touch

# Settings/Options

VR Options can be configured offline at:

%appdata%\SpaceEngineers2\AppData\EngineOptions\OpenVROptions

You will need to restart the game for them to apply.
