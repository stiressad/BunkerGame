using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sever
{
    public enum ScreenMode { Title, Walk, Pause, Note, Panel, Opening, Complete }
    public enum MissionStep { InspectEngine, FindKey, OpenStore, FindFuel, Refuel, StartEngine, ReadNote, FindMark, Unlock, Done }

    public sealed class BunkerGame : MonoBehaviour
    {
        public CharacterController player;
        public Camera eyes;
        public Light flashlight, alarm;
        public Light[] mains;
        public Light[] exitLights;
        public Renderer[] exitFixtures;
        public Color emergencyAmbient = new Color32(30,36,43,255);
        public Color poweredAmbient = new Color32(65,72,72,255);
        bool torchRequested = true;
        public GameObject note, can, engraving;
        public GameObject fuelKey;
        public BunkerTarget fuelDoor;
        Vector3 storeClosed;
        float storeProgress;
        public Transform door, latch, torch;
        public Animator flywheel, vent;
        public Renderer[] fixtures;
        public Material litTube, darkTube;
        public AudioSource fx, generatorSound, roomTone;
        public AudioClip pickup, ignition, switchClick, keyTone, denied, release, page, footstep;
        public AudioClip liftCan, pourFuel;
        float fuelReady;
        public BunkerUI ui;

        public ScreenMode Mode { get; private set; } = ScreenMode.Title;
        public MissionStep Step { get; private set; } = MissionStep.InspectEngine;
        public bool Powered => Step >= MissionStep.ReadNote;
        public bool TorchOn => flashlight.enabled;
        public string Entry { get; private set; } = "";
        public bool BadEntry { get; private set; }
        public string Location => player.transform.position.z > 12 ? "04   Топливная" :
            player.transform.position.z > 4 ? "02   Склад" :
            player.transform.position.x > 4 ? "03   Тамбур" : "01   Пост управления";
        public BunkerTarget Focus { get; private set; }
        public string Message => Time.unscaledTime < messageUntil ? message : "";
        public string Objective => Step switch {
            MissionStep.InspectEngine => "Проверить генератор на складе",
            MissionStep.FindKey => "Взять ключ на столе поста управления",
            MissionStep.OpenStore => "Открыть топливную слева от генератора",
            MissionStep.FindFuel => "Забрать канистру в топливной",
            MissionStep.Refuel => "Заправить резервный генератор",
            MissionStep.StartEngine => "Запустить резервный генератор",
            MissionStep.ReadNote => "Осмотреть стол на посту управления",
            MissionStep.FindMark => "Найти цифры под вентилятором в топливной",
            MissionStep.Unlock => "Тамбур — ввести сумму чисел 3 + 7 + 9",
            _ => "Гермодверь открыта"
        };
        public string Prompt => !Focus ? "" : Focus.kind switch {
            TargetKind.WallCode => "Рассмотреть пометку",
            TargetKind.Fuel => "Взять канистру",
            TargetKind.FuelKey => "Взять ключ от топливной",
            TargetKind.FuelDoor => Step == MissionStep.OpenStore ? "Отпереть топливную" : "Проверить дверь топливной",
            TargetKind.Note => "Прочитать записку",
            TargetKind.Keypad => "Кодовая панель",
            TargetKind.Door => "Осмотреть гермодверь",
            _ => Step == MissionStep.Refuel ? "Заправить генератор" :
                 Step == MissionStep.StartEngine ? (Time.time < fuelReady ? "Идёт заправка…" : "Запустить генератор") :
                 Powered ? "Осмотреть панель генератора" : "Осмотреть генератор"
        };

        float yaw, pitch, fallSpeed, stepDistance, doorTime, messageUntil;
        Vector3 doorClosed, torchRest;
        string message = "";
        int modeFrame;

        void Start()
        {
            yaw = player.transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, eyes.transform.localEulerAngles.x);
            doorClosed = door.position;
            storeClosed = fuelDoor.transform.position;
            torchRest = torch.localPosition;
            SetPower(false);
            can.SetActive(true);
            ui.Initialize(this);
            Show(ScreenMode.Title);
            roomTone.Play();
        }

        void Show(ScreenMode next)
        {
            Mode = next;
            flywheel.speed = vent.speed = next == ScreenMode.Pause ? 0 : 1;
            modeFrame = Time.frameCount;
            Focus = null;
            Cursor.lockState = next == ScreenMode.Walk ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = next != ScreenMode.Walk && next != ScreenMode.Opening;
            flashlight.enabled = torchRequested && next == ScreenMode.Walk;
            torch.gameObject.SetActive(next == ScreenMode.Walk);
            ui.Render(next);
        }

        void Update()
        {
            if (Step >= MissionStep.FindFuel && storeProgress < 1 && Mode != ScreenMode.Pause)
            {
                storeProgress = Mathf.Min(1, storeProgress + Time.deltaTime / 1.15f);
                SwingOpen(fuelDoor.transform,storeClosed,storeProgress);
            }
            var kb = Keyboard.current;
            if (Mode == ScreenMode.Opening) { AnimateDoor(); return; }
            if (Mode == ScreenMode.Complete) return;
            if (Mode != ScreenMode.Pause)
            {
                alarm.intensity = (Powered ? .045f : .32f) * (.68f + .32f * Mathf.Sin(Time.time * 4.7f));
            }
            if (Time.frameCount == modeFrame || kb == null) return;
            switch (Mode)
            {
                case ScreenMode.Title:
                    if (kb.enterKey.wasPressedThisFrame) Begin();
                    break;
                case ScreenMode.Pause:
                    if (kb.escapeKey.wasPressedThisFrame) Resume();
                    break;
                case ScreenMode.Note:
                    if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) Resume();
                    break;
                case ScreenMode.Panel:
                    UpdatePanel(kb);
                    break;
                case ScreenMode.Walk:
                    if (kb.escapeKey.wasPressedThisFrame) { Show(ScreenMode.Pause); return; }
                    if (kb.fKey.wasPressedThisFrame) { torchRequested = !torchRequested; flashlight.enabled = torchRequested; Play(switchClick); }
                    Walk(kb);
                    bool found = Physics.Raycast(eyes.transform.position, eyes.transform.forward, out var hit, flashlight.range,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Focus = found && hit.distance <= 2.85f ? hit.collider.GetComponentInParent<BunkerTarget>() : null;
                    if (torchRequested)
                    {
                        float distance = found ? Mathf.Max(.24f, hit.distance - .22f) : flashlight.range;
                        float intensity = Mathf.Clamp(distance * distance * 1.46f, .10f, 16f);
                        flashlight.intensity = Mathf.Lerp(flashlight.intensity,intensity,1-Mathf.Exp(-18*Time.deltaTime));
                    }
                    if (Focus == fuelDoor && Step >= MissionStep.FindFuel) Focus = null;
                    if (kb.eKey.wasPressedThisFrame && Focus) Use(Focus.kind);
                    break;
            }
        }

        void Walk(Keyboard kb)
        {
            Vector2 look = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            float turn = (kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0);
            yaw += look.x * .105f + turn * 95f * Time.deltaTime;
            pitch = Mathf.Clamp(pitch - look.y * .105f, -79, 79);
            player.transform.rotation = Quaternion.Euler(0, yaw, 0);
            eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            float x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
            float z = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) -
                      (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
            var motion = Vector3.ClampMagnitude(player.transform.right*x + player.transform.forward*z, 1);
            float speed = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? 4.0f : 2.7f;
            fallSpeed = player.isGrounded && fallSpeed < 0 ? -1.5f : Mathf.Max(-18, fallSpeed - 16*Time.deltaTime);
            var last = player.transform.position;
            player.Move((motion*speed + Vector3.up*fallSpeed)*Time.deltaTime);
            var distance = Vector3.ProjectOnPlane(player.transform.position-last, Vector3.up).magnitude;
            stepDistance += distance;
            if (stepDistance > 1.54f && player.isGrounded)
            {
                stepDistance = 0;
                fx.PlayOneShot(footstep, .23f);
            }
            torch.localPosition = torchRest + Vector3.up * (.009f*Mathf.Sin(stepDistance * 4.08f));
        }

        public void Begin() { if (Mode == ScreenMode.Title) Show(ScreenMode.Walk); }
        public void Resume()
        {
            if (Mode == ScreenMode.Note || Mode == ScreenMode.Panel || Mode == ScreenMode.Pause) Show(ScreenMode.Walk);
        }
        public void Replay() => SceneManager.LoadScene(gameObject.scene.name);
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Use(TargetKind kind)
        {
            switch (kind)
            {
                case TargetKind.FuelKey:
                    fuelKey.SetActive(false);
                    Focus = null;
                    Step = MissionStep.OpenStore;
                    Notify("На бирке выцарапано «Топливная». Дверь за складом.", pickup);
                    break;
                case TargetKind.FuelDoor:
                    if (Step == MissionStep.OpenStore)
                    {
                        Step = MissionStep.FindFuel;
                        Focus = null;
                        Notify("Замок поддался.", release);
                    }
                    else
                    {
                        Step = MissionStep.FindKey;
                        Notify("Заперто. Ключ остался на столе дежурного.", denied);
                    }
                    break;
                case TargetKind.Fuel:
                    if (Step != MissionStep.FindFuel) return;
                    can.SetActive(false); Step = MissionStep.Refuel;
                    Focus = null; Notify("Канистра с бензином в руках", liftCan);
                    break;
                case TargetKind.Generator:
                    if (Step < MissionStep.Refuel)
                    {
                        if (Step == MissionStep.InspectEngine) Step = MissionStep.FindKey;
                        Notify("Бак пуст. После утечки весь бензин убрали в топливную.", denied);
                    }
                    else if (Step == MissionStep.Refuel)
                    {
                        Step = MissionStep.StartEngine;
                        fuelReady = Time.time + pourFuel.length;
                        Notify("Заливаю бензин…", pourFuel, pourFuel.length);
                    }
                    else if (Step == MissionStep.StartEngine)
                    {
                        if (Time.time < fuelReady) return;
                        Step = MissionStep.ReadNote; SetPower(true); generatorSound.Play();
                        Notify("Резерв включён. На посту управления загорелся свет.", ignition);
                    }
                    else
                    {
                        Notify("Двигатель работает. Напряжение в норме.", switchClick);
                    }
                    break;
                case TargetKind.WallCode:
                    if (Step == MissionStep.FindMark) Step = MissionStep.Unlock;
                    Notify("Под вентилятором нацарапано     3 + 7 + 9", page, 5);
                    break;
                case TargetKind.Note:
                    if (!Powered) return;
                    if (Step == MissionStep.ReadNote)
                    {
                        Step = MissionStep.FindMark;
                        engraving.SetActive(true);
                    }
                    Play(page); Show(ScreenMode.Note);
                    break;
                case TargetKind.Keypad:
                    if (!Powered) { Notify("Панель обесточена. Требуется резервное питание.", denied); return; }
                    if (Step != MissionStep.Unlock) { Notify(Objective, denied); return; }
                    Entry = ""; BadEntry = false; Play(switchClick); Show(ScreenMode.Panel);
                    break;
                case TargetKind.Door:
                    Notify(Powered ? "Замок закрыт. Справа от двери находится кодовая панель." :
                        "Гермодверь заблокирована. Питание отключено.", denied);
                    break;
            }
        }

        static readonly Key[] Digits = {Key.Digit0,Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,
            Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8,Key.Digit9};
        static readonly Key[] Numpad = {Key.Numpad0,Key.Numpad1,Key.Numpad2,Key.Numpad3,Key.Numpad4,
            Key.Numpad5,Key.Numpad6,Key.Numpad7,Key.Numpad8,Key.Numpad9};
        void UpdatePanel(Keyboard kb)
        {
            if (kb.escapeKey.wasPressedThisFrame) { Resume(); return; }
            for (int i=0; i<10; i++) if (kb[Digits[i]].wasPressedThisFrame || kb[Numpad[i]].wasPressedThisFrame) Digit(i);
            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) Erase();
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
        }
        public void Digit(int digit)
        {
            if (Mode != ScreenMode.Panel) return;
            if (BadEntry) { Entry = ""; BadEntry = false; }
            if (Entry.Length < 2) { Entry += digit.ToString(); Play(keyTone); }
        }
        public void Erase()
        {
            if (Mode != ScreenMode.Panel) return;
            if (BadEntry) Entry = "";
            else if (Entry.Length > 0) Entry = Entry.Substring(0,Entry.Length-1);
            BadEntry = false; Play(keyTone);
        }
        public void Submit()
        {
            if (Mode != ScreenMode.Panel) return;
            if (Entry != "19") { BadEntry = true; Play(denied); return; }
            Step = MissionStep.Done; Play(release); Show(ScreenMode.Opening);
            foreach(var lamp in exitLights) lamp.enabled = true;
            SetTubes(exitFixtures,true);
            Vector3 view = door.position + Vector3.up*1.35f - eyes.transform.position;
            openingStart = eyes.transform.rotation;
            openingTarget = Quaternion.LookRotation(view, Vector3.up);
        }
        Quaternion openingStart, openingTarget;
        static void SwingOpen(Transform leaf,Vector3 closed,float fraction)
        {
            Vector3 hinge = closed + new Vector3(-1.09f,0,.12f);
            Quaternion turn = Quaternion.Euler(0,-90f*Mathf.SmoothStep(0,1,fraction),0);
            leaf.SetPositionAndRotation(hinge + turn*(closed-hinge),turn);
        }
        void AnimateDoor()
        {
            doorTime += Time.deltaTime;
            eyes.transform.rotation = Quaternion.Slerp(openingStart, openingTarget, Mathf.SmoothStep(0,1,doorTime/.8f));
            latch.localRotation = Quaternion.Euler(0,0,Mathf.SmoothStep(0,115,doorTime/.8f));
            SwingOpen(door,doorClosed,Mathf.Clamp01((doorTime-.55f)/2.05f));
            if (doorTime > 3.35f) Show(ScreenMode.Complete);
        }
        void SetPower(bool on)
        {
            RenderSettings.ambientLight = on ? poweredAmbient : emergencyAmbient;
            flywheel.enabled = vent.enabled = on;
            foreach (var light in mains) light.enabled = on;
            SetTubes(fixtures,on);
            note.SetActive(on); engraving.SetActive(false);
        }
        void SetTubes(Renderer[] tubes,bool on)
        {
            foreach (var r in tubes)
            {
                var ms = r.sharedMaterials;
                for (int i=0;i<ms.Length;i++) if (ms[i] == litTube || ms[i] == darkTube) ms[i] = on ? litTube : darkTube;
                r.sharedMaterials = ms;
            }
        }
        void Notify(string value, AudioClip sound, float seconds=3.6f)
        {
            message = value; messageUntil = Time.unscaledTime+seconds; Play(sound);
        }
        void Play(AudioClip clip) => fx.PlayOneShot(clip);
        void OnApplicationFocus(bool focus)
        {
            if (!focus && Mode == ScreenMode.Walk && ui != null) Show(ScreenMode.Pause);
        }
    }
}
