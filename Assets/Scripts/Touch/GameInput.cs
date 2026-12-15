using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Único lugar que lê os comandos do jogador. Soma teclado, mouse e controles de toque,
/// então o resto do jogo não precisa saber em que aparelho está rodando.
/// </summary>
public static class GameInput
{
    /// <summary>Controles na tela. Nulo no computador.</summary>
    public static TouchControls Touch { get; set; }

    /// <summary>Com o menu principal aberto, nenhum comando chega ao jogo.</summary>
    public static bool Blocked { get; set; }

    static bool HasTouch => Touch != null && !Blocked;

    // Digitando em um campo, letras e números não podem virar comandos (1 e 2 ligam os motores).
    static bool Typing
    {
        get
        {
            GameObject selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return selected && (selected.TryGetComponent(out InputField field) && field.isFocused
                             || selected.TryGetComponent(out TMP_InputField tmpField) && tmpField.isFocused);
        }
    }

    static bool KeyPressed(KeyCode key) => Input.GetKeyDown(key) && !Blocked && !Typing;
    static bool KeyHeld(KeyCode key) => Input.GetKey(key) && !Blocked;
    static float Axis(string name) => Blocked ? 0f : Input.GetAxis(name);

    public static float Vertical => Add(Axis("Vertical"), HasTouch ? Touch.Stick.y : 0f);
    public static float Horizontal => Add(Axis("Horizontal"), HasTouch ? Touch.Stick.x : 0f);
    public static float Yaw => Add(Axis("Yaw"), HasTouch ? Touch.Rudder : 0f);

    public static bool ThrottleUp => KeyHeld(KeyCode.LeftShift);
    /// <summary>Reduz a potência e freia; no chão, também aciona o reverso.</summary>
    public static bool Brake => KeyHeld(KeyCode.LeftControl) || HasTouch && Touch.BrakeHeld;
    public static bool Sprint => KeyHeld(KeyCode.LeftShift) || HasTouch && Touch.SprintHeld;

    public static bool JumpPressed => KeyPressed(KeyCode.Space) || HasTouch && Touch.JumpPressed;
    public static bool InteractPressed => KeyPressed(KeyCode.R) || HasTouch && Touch.InteractPressed;
    public static bool NextCameraPressed => KeyPressed(KeyCode.C) || HasTouch && Touch.CameraPressed;
    public static bool NextFlapPressed => KeyPressed(KeyCode.G) || HasTouch && Touch.FlapsPressed;
    public static bool AutopilotPressed => KeyPressed(KeyCode.P);
    /// <summary>Muda a altitude do piloto automático: 1 = mais alto, -1 = mais baixo, 0 = nada.</summary>
    public static int AutopilotAltitudeStep => KeyPressed(KeyCode.Equals) || KeyPressed(KeyCode.KeypadPlus) ? 1
                                             : KeyPressed(KeyCode.Minus) || KeyPressed(KeyCode.KeypadMinus) ? -1 : 0;
    /// <summary>Recolhe ou baixa o trem. Ainda não tem botão no toque.</summary>
    public static bool GearPressed => KeyPressed(KeyCode.L);

    /// <summary>Abre e fecha o menu do céu. No toque, o próprio menu tem o botão.</summary>
    public static bool MenuPressed => KeyPressed(KeyCode.M);

    /// <summary>No toque, um botão só liga ou desliga todos os motores.</summary>
    public static bool EnginePressed(KeyCode key) => KeyPressed(key) || HasTouch && Touch.EnginesPressed;

    /// <summary>Quanto girar a câmera neste quadro, nas mesmas unidades do mouse.</summary>
    public static Vector2 Look
    {
        get
        {
            Vector2 look = HasTouch ? Touch.Look : Vector2.zero;
            if (!Blocked && Input.GetMouseButton(1)) look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            return look;
        }
    }

    public static float Zoom => Axis("Mouse ScrollWheel") + (HasTouch ? Touch.Zoom : 0f);

    static float Add(float a, float b) => Mathf.Clamp(a + b, -1f, 1f);
}
