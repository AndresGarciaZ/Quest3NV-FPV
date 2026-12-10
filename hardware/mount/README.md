# Camera mount (3D print)

STEP files (AP214) for the head mount that holds the NV camera on the Quest 3. There are no STL files: most slicers
(PrusaSlicer, OrcaSlicer, Bambu Studio) open STEP directly, or export STL/3MF from any CAD program.

| File | Part |
|---|---|
| `imx585SensorMount_LensHolder1of3.STEP` | 1 of 3: mount for a C-mount lens and the 38 × 38 × 7 mm dual-stack sensor board |
| `questMount2of3.STEP` | 2 of 3: holds the sensor and lens on the Quest 3 |
| `lockBracket3of3.STEP` | 3 of 3: locks everything together and attaches to the head strap for rigidity |
| `mountDimensions.JPG` | Main part measurements |

Notes for printing and fitting:

- The camera board's lens base uses a **28 × 28 mm M2 hole pattern**; the 16 mm C-mount lens goes on a printed
  C-mount thread.
- The camera sits **upside down** in the reference mount; the viewer rotates the picture 180° by default
  (left grip + left stick click to change).
- The camera is offset from your eyes, so close objects show some parallax. Small aiming errors are corrected in the
  headset (right grip + right stick).
- Print in a heat-tolerant, slightly flexible material (PETG, ABS or ASA); the camera board warms up in use.
  Black PLA at 0.08 mm layer height with a 0.4 mm nozzle also produced working C-mount threads and held up in
  sub-zero temperatures.
- Leave room for the USB-C plug to go in **both ways round**: the USB 3 link depends on the plug seating fully
  (a loose plug drops the camera to USB 2 and limits the modes).
- Attach the Quest mount with double-sided tape. You **will** bump your head, and it's better for the mount to come
  off than for the lens or sensor to break.

Licence: CC BY-NC-SA 4.0, see [`../LICENSE.md`](../LICENSE.md).
