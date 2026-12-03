using System;
using System.Drawing;
using System.Collections;
using System.Globalization;
using System.Reflection;
using DrawingPoint = System.Drawing.Point;
using System.Threading;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using WiimoteLib;

namespace WiiRemotePlayPad
{
    public sealed class MainForm : Form
    {
        private readonly object _snapshotLock = new object();
        private InputSnapshot _latest;
        private Wiimote _wiimote;
        private ViGEmClient _vigemClient;
        private IDualShock4Controller _virtualPad;
        private readonly System.Windows.Forms.Timer _timer;
        private bool _running;

        private double _irCenterX = 0.5;
        private double _irCenterY = 0.5;
        private bool _tiltCenterReady;
        private double _tiltCenterRoll;
        private double _tiltCenterPitch;
        private float _smoothAimX;
        private float _smoothAimY;

        private Button _connectButton;
        private Button _disconnectButton;
        private Button _calibrateButton;
        private Label _statusLabel;
        private Label _sensitivityLabel;
        private TrackBar _sensitivity;
        private CheckBox _reverseAimX;
        private CheckBox _reverseAimY;
        private CheckBox _reverseStickY;
        private CheckBox _useIr;

        // The ViGEm interface exposes setters but not the concrete report batching
        // helpers. Cache the last state so AutoSubmitReport's default (true) only
        // emits reports for values that actually changed.
        private bool _hasOutputState;
        private byte _lastLeftX = 128, _lastLeftY = 128, _lastRightX = 128, _lastRightY = 128;
        private byte _lastLeftTrigger, _lastRightTrigger;
        private bool _lastCross, _lastR2, _lastR1, _lastTriangle, _lastSquare, _lastCircle, _lastOptions;
        private bool _lastL1, _lastL2;
        private DualShock4DPadDirection _lastDpad = DualShock4DPadDirection.None;

        public MainForm()
        {
            Text = "Wii Remote + Nunchuk → PlayStation Controller";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 535);
            MinimumSize = new Size(760, 535);
            MaximumSize = new Size(760, 535);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            BuildUi();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 8; // Output at up to ~125 Hz. Wiimote reports are usually slower.
            _timer.Tick += Timer_Tick;
            FormClosing += MainForm_FormClosing;
        }

        private void BuildUi()
        {
            var heading = new Label
            {
                Text = "Wii Remote Play Pad",
                Font = new Font("Segoe UI", 19F, FontStyle.Bold),
                AutoSize = true,
                Location = new DrawingPoint(22, 18)
            };
            Controls.Add(heading);

            var subtitle = new Label
            {
                Text = "Turns a Wii Remote + Nunchuk into a virtual PlayStation DualShock 4 controller.",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Location = new DrawingPoint(25, 57)
            };
            Controls.Add(subtitle);

            _connectButton = new Button
            {
                Text = "Connect Wii Remote",
                Location = new DrawingPoint(25, 100),
                Size = new Size(170, 42),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            };
            _connectButton.Click += ConnectButton_Click;
            Controls.Add(_connectButton);

            _disconnectButton = new Button
            {
                Text = "Disconnect",
                Location = new DrawingPoint(205, 100),
                Size = new Size(120, 42),
                Enabled = false
            };
            _disconnectButton.Click += delegate { StopBridge(); };
            Controls.Add(_disconnectButton);

            _calibrateButton = new Button
            {
                Text = "Calibrate aim (point at screen centre)",
                Location = new DrawingPoint(345, 100),
                Size = new Size(385, 42),
                Enabled = false
            };
            _calibrateButton.Click += CalibrateButton_Click;
            Controls.Add(_calibrateButton);

            var statusGroup = new GroupBox
            {
                Text = "Connection status",
                Location = new DrawingPoint(25, 160),
                Size = new Size(705, 78)
            };
            Controls.Add(statusGroup);

            _statusLabel = new Label
            {
                Text = "Not connected. Pair the Wii Remote in Windows Bluetooth settings, then click Connect.",
                Location = new DrawingPoint(14, 27),
                Size = new Size(675, 34),
                AutoEllipsis = true
            };
            statusGroup.Controls.Add(_statusLabel);

            var aimGroup = new GroupBox
            {
                Text = "Motion aiming",
                Location = new DrawingPoint(25, 250),
                Size = new Size(705, 145)
            };
            Controls.Add(aimGroup);

            _useIr = new CheckBox
            {
                Text = "Use the Wii Remote IR camera when the sensor bar is visible (recommended)",
                Checked = true,
                AutoSize = true,
                Location = new DrawingPoint(15, 25)
            };
            aimGroup.Controls.Add(_useIr);

            _sensitivity = new TrackBar
            {
                Minimum = 50,
                Maximum = 400,
                Value = 180,
                TickFrequency = 50,
                SmallChange = 10,
                LargeChange = 25,
                Location = new DrawingPoint(12, 57),
                Size = new Size(365, 48)
            };
            _sensitivity.Scroll += delegate { UpdateSensitivityText(); };
            aimGroup.Controls.Add(_sensitivity);

            _sensitivityLabel = new Label
            {
                Text = "Aim sensitivity: 1.80×",
                Location = new DrawingPoint(385, 68),
                AutoSize = true
            };
            aimGroup.Controls.Add(_sensitivityLabel);

            _reverseAimX = new CheckBox
            {
                Text = "Reverse aim X",
                AutoSize = true,
                Location = new DrawingPoint(15, 110)
            };
            aimGroup.Controls.Add(_reverseAimX);

            _reverseAimY = new CheckBox
            {
                Text = "Reverse aim Y",
                AutoSize = true,
                Location = new DrawingPoint(150, 110)
            };
            aimGroup.Controls.Add(_reverseAimY);

            _reverseStickY = new CheckBox
            {
                Text = "Reverse Nunchuk stick Y",
                AutoSize = true,
                Location = new DrawingPoint(285, 110)
            };
            aimGroup.Controls.Add(_reverseStickY);

            var mappingGroup = new GroupBox
            {
                Text = "Default button mapping",
                Location = new DrawingPoint(25, 407),
                Size = new Size(705, 105)
            };
            Controls.Add(mappingGroup);

            var mappingText = new Label
            {
                Location = new DrawingPoint(14, 23),
                Size = new Size(675, 73),
                Text = "Nunchuk stick → Left stick     C → L1     Z → L2\r\n" +
                       "Wii A → Cross     B (trigger) → R2     1 → R1     2 → Triangle\r\n" +
                       "+ → Square     − → Circle     Home → Options     D-pad → D-pad",
                Font = new Font("Segoe UI", 9F)
            };
            mappingGroup.Controls.Add(mappingText);
        }

        private void UpdateSensitivityText()
        {
            _sensitivityLabel.Text = "Aim sensitivity: " + (_sensitivity.Value / 100.0).ToString("0.00") + "×";
        }

        private void ConnectButton_Click(object sender, EventArgs e)
        {
            if (_running) return;

            try
            {
                // Create the virtual PlayStation pad first. ViGEmBus must already be installed.
                _vigemClient = new ViGEmClient();
                _virtualPad = _vigemClient.CreateDualShock4Controller();
                // The public interface's setters auto-submit reports. We cache the
                // last values below to avoid unnecessary USB-style updates.
                _virtualPad.Connect();
                _hasOutputState = false;

                _wiimote = new Wiimote();
                _wiimote.WiimoteChanged += Wiimote_WiimoteChanged;
                _wiimote.WiimoteExtensionChanged += Wiimote_WiimoteExtensionChanged;
                _wiimote.Connect();
                _wiimote.SetReportType(InputReport.IRExtensionAccel, true);

                try { _wiimote.SetLEDs(true, false, false, false); }
                catch { /* LEDs are cosmetic; continue if this Bluetooth stack rejects it. */ }

                lock (_snapshotLock)
                {
                    _latest = new InputSnapshot();
                }

                _tiltCenterReady = false;
                _smoothAimX = 0;
                _smoothAimY = 0;
                _running = true;
                _timer.Start();

                _connectButton.Enabled = false;
                _disconnectButton.Enabled = true;
                _calibrateButton.Enabled = true;
                _statusLabel.Text = "Connected. Move the Nunchuk stick; aim at the screen. Click Calibrate with the remote pointed at screen centre.";
            }
            catch (Exception ex)
            {
                StopBridge();
                MessageBox.Show(
                    "Could not start the controller bridge.\r\n\r\n" + ex.Message +
                    "\r\n\r\nCheck that ViGEmBus is installed and that the Wii Remote is paired and awake (press 1 + 2).",
                    "Connection failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _statusLabel.Text = "Connection failed: " + ex.Message;
            }
        }

        private void Wiimote_WiimoteChanged(object sender, WiimoteChangedEventArgs e)
        {
            try
            {
                WiimoteState state = e.WiimoteState;
                NunchukState nunchuk = state.NunchukState;
                IRState ir = state.IRState;
                var b = state.ButtonState;

                // WiimoteLib 1.7 exposes vectors as nested Point/PointF structures
                // (Joystick, IRSensors[].Position, AccelState.Values). Read those
                // structures through reflection so this app also tolerates the
                // small naming differences between compatible WiimoteLib builds.
                float stickX, stickY;
                ReadNunchukStick(nunchuk, out stickX, out stickY);

                float irX, irY;
                bool irReady = TryReadIrMidpoint(ir, out irX, out irY);

                float accelX, accelY, accelZ;
                ReadAcceleration(state.AccelState, GetMemberValue(state, "AccelCalibrationInfo"),
                    out accelX, out accelY, out accelZ);

                var snapshot = new InputSnapshot
                {
                    A = b.A,
                    B = b.B,
                    One = b.One,
                    Two = b.Two,
                    Plus = b.Plus,
                    Minus = b.Minus,
                    Home = b.Home,
                    Up = b.Up,
                    Down = b.Down,
                    Left = b.Left,
                    Right = b.Right,
                    NunchukAttached = state.ExtensionType == ExtensionType.Nunchuk,
                    NunchukC = nunchuk.C,
                    NunchukZ = nunchuk.Z,
                    NunchukX = stickX,
                    NunchukY = stickY,
                    IrReady = irReady,
                    IrX = irX,
                    IrY = irY,
                    AccelX = accelX,
                    AccelY = accelY,
                    AccelZ = accelZ,
                    ReceivedUtc = DateTime.UtcNow
                };

                lock (_snapshotLock)
                {
                    _latest = snapshot;
                }
            }
            catch
            {
                // Never let an occasional malformed Bluetooth report kill the input thread.
            }
        }

        private void Wiimote_WiimoteExtensionChanged(object sender, WiimoteExtensionChangedEventArgs e)
        {
            // The extension can be hot-plugged while the remote is connected.
            try
            {
                Wiimote current = _wiimote;
                if (current != null)
                    current.SetReportType(InputReport.IRExtensionAccel, true);
            }
            catch { }
        }


        // Access public fields/properties by name without binding the source to one
        // WiimoteLib build's exact nested vector implementation.
        private static object GetMemberValue(object instance, params string[] names)
        {
            if (instance == null) return null;
            Type type = instance.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;

            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    FieldInfo field = type.GetField(names[i], flags);
                    if (field != null) return field.GetValue(instance);

                    PropertyInfo property = type.GetProperty(names[i], flags);
                    if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
                        return property.GetValue(instance, null);
                }
                catch { }
            }
            return null;
        }

        private static bool TryReadNumber(object instance, string memberName, out float value)
        {
            value = 0f;
            object raw = GetMemberValue(instance, memberName);
            if (raw == null) return false;
            try
            {
                value = Convert.ToSingle(raw, CultureInfo.InvariantCulture);
                return !float.IsNaN(value) && !float.IsInfinity(value);
            }
            catch { return false; }
        }

        private static bool TryReadXY(object point, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            return TryReadNumber(point, "X", out x) && TryReadNumber(point, "Y", out y);
        }

        private static bool TryReadXYZ(object point, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            return TryReadNumber(point, "X", out x) &&
                   TryReadNumber(point, "Y", out y) &&
                   TryReadNumber(point, "Z", out z);
        }

        private static void ReadNunchukStick(object nunchuk, out float x, out float y)
        {
            x = y = 0f;

            object normalized = GetMemberValue(nunchuk, "Joystick", "NormalizedJoystick");
            if (TryReadXY(normalized, out x, out y)) return;

            // Older/alternate builds may expose only the raw 0..255 stick values.
            object raw = GetMemberValue(nunchuk, "RawJoystick");
            float rawX, rawY;
            bool hasRaw = TryReadXY(raw, out rawX, out rawY);
            if (!hasRaw)
                hasRaw = TryReadNumber(nunchuk, "RawX", out rawX) &&
                         TryReadNumber(nunchuk, "RawY", out rawY);
            if (hasRaw)
            {
                object calibration = GetMemberValue(nunchuk, "CalibrationInfo");
                x = NormalizeRawStickAxis(rawX, calibration, "X");
                y = NormalizeRawStickAxis(rawY, calibration, "Y");
                return;
            }

            // Keep compatibility with builds which expose normalized X/Y directly.
            TryReadNumber(nunchuk, "X", out x);
            TryReadNumber(nunchuk, "Y", out y);
        }

        private static float NormalizeRawStickAxis(float raw, object calibration, string axis)
        {
            float mid, min, max;
            if (TryReadNumber(calibration, "Mid" + axis, out mid) &&
                TryReadNumber(calibration, "Min" + axis, out min) &&
                TryReadNumber(calibration, "Max" + axis, out max) && max > min)
                return Clamp((raw - mid) / (max - min), -0.5f, 0.5f);

            return Clamp((raw - 127.5f) / 255f, -0.5f, 0.5f);
        }

        private static bool TryReadIrMidpoint(object irState, out float x, out float y)
        {
            x = y = 0f;
            object sensorsObject = GetMemberValue(irState, "IRSensors", "Sensors");
            IList sensors = sensorsObject as IList;
            if (sensors == null && sensorsObject is Array)
                sensors = new ArrayList((Array)sensorsObject);
            if (sensors == null || sensors.Count < 2) return false;

            object first = sensors[0];
            object second = sensors[1];
            object found0 = GetMemberValue(first, "Found");
            object found1 = GetMemberValue(second, "Found");
            if (!(found0 is bool) || !(bool)found0 || !(found1 is bool) || !(bool)found1)
                return false;

            // Prefer the library's precomputed normalized midpoint when available.
            object midpoint = GetMemberValue(irState, "Midpoint", "MidPoint");
            if (TryReadXY(midpoint, out x, out y)) return true;

            object position0 = GetMemberValue(first, "Position");
            object position1 = GetMemberValue(second, "Position");
            float x0, y0, x1, y1;
            if (TryReadXY(position0, out x0, out y0) && TryReadXY(position1, out x1, out y1))
            {
                x = (x0 + x1) * 0.5f;
                y = (y0 + y1) * 0.5f;
                return true;
            }

            // RawPosition is in the camera's 1024x768 coordinate space.
            object raw0 = GetMemberValue(first, "RawPosition");
            object raw1 = GetMemberValue(second, "RawPosition");
            if (TryReadXY(raw0, out x0, out y0) && TryReadXY(raw1, out x1, out y1))
            {
                x = ((x0 + x1) * 0.5f) / 1023f;
                y = ((y0 + y1) * 0.5f) / 767f;
                return true;
            }
            return false;
        }

        private static void ReadAcceleration(object accelState, object calibration,
            out float x, out float y, out float z)
        {
            x = y = z = 0f;
            object values = GetMemberValue(accelState, "Values", "NormalizedValues");
            if (TryReadXYZ(values, out x, out y, out z)) return;

            if (TryReadXYZ(accelState, out x, out y, out z)) return;

            object raw = GetMemberValue(accelState, "RawValues");
            float rawX, rawY, rawZ;
            if (TryReadXYZ(raw, out rawX, out rawY, out rawZ))
            {
                x = NormalizeRawAcceleration(rawX, calibration, "X");
                y = NormalizeRawAcceleration(rawY, calibration, "Y");
                z = NormalizeRawAcceleration(rawZ, calibration, "Z");
            }
        }

        private static float NormalizeRawAcceleration(float raw, object calibration, string axis)
        {
            float zero, gravity;
            if (TryReadNumber(calibration, axis + "0", out zero) &&
                TryReadNumber(calibration, axis + "G", out gravity) &&
                Math.Abs(gravity - zero) > 0.001f)
                return (raw - zero) / (gravity - zero);
            return (raw - 128f) / 85f;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (!_running || _virtualPad == null) return;

            InputSnapshot s;
            lock (_snapshotLock) s = _latest;

            bool fresh = s.ReceivedUtc != default(DateTime) &&
                         (DateTime.UtcNow - s.ReceivedUtc).TotalMilliseconds < 350.0;

            if (!fresh)
            {
                s = new InputSnapshot();
                _smoothAimX = 0;
                _smoothAimY = 0;
            }

            // Nunchuk analogue stick: WiimoteLib normalizes X/Y to roughly -0.5..+0.5.
            float leftX = s.NunchukAttached ? Clamp(s.NunchukX * 2.0f, -1f, 1f) : 0f;
            float leftY = s.NunchukAttached ? Clamp(-s.NunchukY * 2.0f, -1f, 1f) : 0f;
            if (_reverseStickY.Checked) leftY = -leftY;

            float aimX = 0;
            float aimY = 0;
            string aimMode = "Aim: waiting for input";

            if (fresh)
            {
                if (!_tiltCenterReady)
                    CaptureTiltCentre(s);

                float sensitivity = _sensitivity.Value / 100.0f;

                if (_useIr.Checked && s.IrReady)
                {
                    // IR camera coordinates are normalized 0..1. With the bar fixed at
                    // the screen, moving the remote right makes the detected bar move left.
                    aimX = (float)(_irCenterX - s.IrX) * 2.4f * sensitivity;
                    aimY = (float)(s.IrY - _irCenterY) * 2.4f * sensitivity;
                    aimMode = "Aim: IR sensor bar (best tracking)";
                }
                else
                {
                    double roll, pitch;
                    GetRollPitch(s.AccelX, s.AccelY, s.AccelZ, out roll, out pitch);
                    aimX = (float)(roll - _tiltCenterRoll) * 2.4f * sensitivity;
                    aimY = (float)(pitch - _tiltCenterPitch) * 2.4f * sensitivity;
                    aimMode = "Aim: accelerometer tilt fallback";
                }

                if (_reverseAimX.Checked) aimX = -aimX;
                if (_reverseAimY.Checked) aimY = -aimY;

                aimX = ApplyDeadZone(Clamp(aimX, -1f, 1f), 0.025f);
                aimY = ApplyDeadZone(Clamp(aimY, -1f, 1f), 0.025f);

                // Gentle low-pass smoothing to reduce hand jitter without adding much lag.
                _smoothAimX += (aimX - _smoothAimX) * 0.42f;
                _smoothAimY += (aimY - _smoothAimY) * 0.42f;
            }
            else
            {
                aimMode = "Aim: no fresh Wii Remote data";
            }

            // ViGEm's public IDualShock4Controller interface exposes individual
            // setters (each submits automatically). Only send changed values; this
            // keeps the number of native reports low while retaining responsive aim.
            try
            {
                SetAxisIfChanged(DualShock4Axis.LeftThumbX, ToAxisX(leftX), ref _lastLeftX);
                SetAxisIfChanged(DualShock4Axis.LeftThumbY, ToAxisY(leftY), ref _lastLeftY);
                SetAxisIfChanged(DualShock4Axis.RightThumbX, ToAxisX(_smoothAimX), ref _lastRightX);
                SetAxisIfChanged(DualShock4Axis.RightThumbY, ToAxisY(_smoothAimY), ref _lastRightY);

                SetButtonIfChanged(DualShock4Button.Cross, fresh && s.A, ref _lastCross);
                SetButtonIfChanged(DualShock4Button.TriggerRight, fresh && s.B, ref _lastR2);
                SetSliderIfChanged(DualShock4Slider.RightTrigger, (byte)(fresh && s.B ? 255 : 0), ref _lastRightTrigger);
                SetButtonIfChanged(DualShock4Button.ShoulderRight, fresh && s.One, ref _lastR1);
                SetButtonIfChanged(DualShock4Button.Triangle, fresh && s.Two, ref _lastTriangle);
                SetButtonIfChanged(DualShock4Button.Square, fresh && s.Plus, ref _lastSquare);
                SetButtonIfChanged(DualShock4Button.Circle, fresh && s.Minus, ref _lastCircle);
                SetButtonIfChanged(DualShock4Button.Options, fresh && s.Home, ref _lastOptions);

                SetButtonIfChanged(DualShock4Button.ShoulderLeft, fresh && s.NunchukAttached && s.NunchukC, ref _lastL1);
                SetButtonIfChanged(DualShock4Button.TriggerLeft, fresh && s.NunchukAttached && s.NunchukZ, ref _lastL2);
                SetSliderIfChanged(DualShock4Slider.LeftTrigger,
                    (byte)(fresh && s.NunchukAttached && s.NunchukZ ? 255 : 0), ref _lastLeftTrigger);

                DualShock4DPadDirection dpad = fresh ? GetDpadDirection(s) : DualShock4DPadDirection.None;
                if (!_hasOutputState || !_lastDpad.Equals(dpad))
                {
                    _virtualPad.SetDPadDirection(dpad);
                    _lastDpad = dpad;
                }
                _hasOutputState = true;
            }
            catch (Exception ex)
            {
                _statusLabel.Text = "Virtual controller output error: " + ex.Message;
                return;
            }

            string extensionText = s.NunchukAttached ? "Nunchuk detected" : "Nunchuk not detected";
            string irText = s.IrReady ? "2 IR points" : "IR bar not seen";
            _statusLabel.Text = fresh
                ? "Virtual DualShock 4 active  |  " + extensionText + "  |  " + irText + "  |  " + aimMode
                : "No fresh Wii Remote data — virtual controller is neutralized. Press 1 + 2 if it went to sleep.";
        }

        private void SetAxisIfChanged(DualShock4Axis axis, byte value, ref byte previous)
        {
            if (!_hasOutputState || previous != value)
            {
                _virtualPad.SetAxisValue(axis, value);
                previous = value;
            }
        }

        private void SetButtonIfChanged(DualShock4Button button, bool pressed, ref bool previous)
        {
            if (!_hasOutputState || previous != pressed)
            {
                _virtualPad.SetButtonState(button, pressed);
                previous = pressed;
            }
        }

        private void SetSliderIfChanged(DualShock4Slider slider, byte value, ref byte previous)
        {
            if (!_hasOutputState || previous != value)
            {
                _virtualPad.SetSliderValue(slider, value);
                previous = value;
            }
        }

        private static DualShock4DPadDirection GetDpadDirection(InputSnapshot s)
        {
            if (s.Up && s.Right) return DualShock4DPadDirection.Northeast;
            if (s.Up && s.Left) return DualShock4DPadDirection.Northwest;
            if (s.Down && s.Right) return DualShock4DPadDirection.Southeast;
            if (s.Down && s.Left) return DualShock4DPadDirection.Southwest;
            if (s.Up) return DualShock4DPadDirection.North;
            if (s.Down) return DualShock4DPadDirection.South;
            if (s.Left) return DualShock4DPadDirection.West;
            if (s.Right) return DualShock4DPadDirection.East;
            return DualShock4DPadDirection.None;
        }

        private void CalibrateButton_Click(object sender, EventArgs e)
        {
            InputSnapshot s;
            lock (_snapshotLock) s = _latest;

            if (s.ReceivedUtc == default(DateTime) || (DateTime.UtcNow - s.ReceivedUtc).TotalMilliseconds > 500)
            {
                MessageBox.Show("No current Wii Remote data. Connect or wake the remote first.",
                    "Cannot calibrate", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_useIr.Checked && s.IrReady)
            {
                _irCenterX = s.IrX;
                _irCenterY = s.IrY;
                _statusLabel.Text = "IR aim calibrated. Keep the sensor bar fixed above or below the screen.";
            }
            else
            {
                CaptureTiltCentre(s);
                _statusLabel.Text = "Tilt aim calibrated. Hold the Wii Remote in your normal neutral aiming pose.";
            }

            _smoothAimX = 0;
            _smoothAimY = 0;
        }

        private void CaptureTiltCentre(InputSnapshot s)
        {
            double roll, pitch;
            GetRollPitch(s.AccelX, s.AccelY, s.AccelZ, out roll, out pitch);
            _tiltCenterRoll = roll;
            _tiltCenterPitch = pitch;
            _tiltCenterReady = true;
        }

        private static void GetRollPitch(float ax, float ay, float az, out double roll, out double pitch)
        {
            roll = Math.Atan2(ax, az);
            double denom = Math.Sqrt((ax * ax) + (az * az));
            pitch = Math.Atan2(-ay, Math.Max(0.0001, denom));
        }

        private static float ApplyDeadZone(float value, float deadZone)
        {
            float abs = Math.Abs(value);
            if (abs <= deadZone) return 0;
            float scaled = (abs - deadZone) / (1f - deadZone);
            return Math.Sign(value) * scaled;
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static byte ToAxisX(float value)
        {
            int raw = (int)Math.Round(128.0 + Clamp(value, -1f, 1f) * 127.0);
            return (byte)Math.Max(0, Math.Min(255, raw));
        }

        // DS4 axis bytes use 0 for up and 255 for down.
        // The logical value passed here is positive-up.
        private static byte ToAxisY(float positiveUp)
        {
            int raw = (int)Math.Round(128.0 - Clamp(positiveUp, -1f, 1f) * 127.0);
            return (byte)Math.Max(0, Math.Min(255, raw));
        }

        private void StopBridge()
        {
            _running = false;
            if (_timer != null) _timer.Stop();

            try
            {
                if (_wiimote != null)
                {
                    _wiimote.WiimoteChanged -= Wiimote_WiimoteChanged;
                    _wiimote.WiimoteExtensionChanged -= Wiimote_WiimoteExtensionChanged;
                    try { _wiimote.Disconnect(); } catch { }
                    try { _wiimote.Dispose(); } catch { }
                    _wiimote = null;
                }
            }
            catch { }

            try
            {
                if (_virtualPad != null)
                {
                    try { _virtualPad.Disconnect(); } catch { }
                    try { _virtualPad.Dispose(); } catch { }
                    _virtualPad = null;
                }
                _hasOutputState = false;
            }
            catch { }

            try
            {
                if (_vigemClient != null)
                {
                    _vigemClient.Dispose();
                    _vigemClient = null;
                }
            }
            catch { }

            if (_connectButton != null) _connectButton.Enabled = true;
            if (_disconnectButton != null) _disconnectButton.Enabled = false;
            if (_calibrateButton != null) _calibrateButton.Enabled = false;
            if (_statusLabel != null) _statusLabel.Text = "Disconnected. The virtual DualShock 4 has been removed.";
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            StopBridge();
        }

        private struct InputSnapshot
        {
            public bool A, B, One, Two, Plus, Minus, Home;
            public bool Up, Down, Left, Right;
            public bool NunchukAttached, NunchukC, NunchukZ;
            public float NunchukX, NunchukY;
            public bool IrReady;
            public float IrX, IrY;
            public float AccelX, AccelY, AccelZ;
            public DateTime ReceivedUtc;
        }
    }
}
