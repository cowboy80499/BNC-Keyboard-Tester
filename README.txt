BNC Laptop & Computers - Keyboard Tester  (native C# / WinForms, .NET Framework 4.8)

VISUAL STUDIO
1. Visual Studio 2022 -> Installer -> workload ".NET desktop development" (includes .NET Framework 4.8 targeting).
2. Double-click BNC-Keyboard-Tester.sln, set configuration to Release, press F5 (or Build > Build Solution).
3. Result: bin\Release\net48\BNC-Keyboard-Tester.exe  (single small exe, fonts are embedded).

FILES
Board.cs     - key layout, press states, animations, ALL drawing (heat colours, shockwave, LED strip, LCD, knob)
MainForm.cs  - fullscreen borderless window, timer, mouse (x button, knob hold-to-reset), low-level keyboard hook
Program.cs   - entry point (DPI aware)
Fonts\       - JetBrains Mono / Space Grotesk (embedded)

HOW IT BEHAVES
- Win key / Caps Lock / Alt+Tab are swallowed by the keyboard hook ONLY while this window is in front.
- Exit: click the x (top right) OR hold Esc for 2 seconds.
- Reset: hold the knob (top right of the keyboard) with the mouse for ~1 second.
- Ctrl+Alt+Del can never be blocked by any program.
