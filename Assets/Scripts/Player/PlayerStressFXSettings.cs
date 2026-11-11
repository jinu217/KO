using UnityEngine;

public enum MachineNoiseStyle
{
    [InspectorName("기존 지직거림")] Static = 0,
    [InspectorName("가로 신호 간섭")] HorizontalInterference = 1,
    [InspectorName("세로 신호 간섭")] VerticalInterference = 2
}

[CreateAssetMenu(menuName = "Effects/Player Stress Screen Settings")]
public sealed class PlayerStressFXSettings : ScriptableObject
{
    [Header("전체 효과 / 0이면 즉시 해제")]
    public bool effectsEnabled = true;
    [Range(0, 1)] public float intensity = 1;
    [Header("기계 장비: 전체 장착 개수에 비례하는 화면 지직거림")]
    public bool machineNoise = true;
    public MachineNoiseStyle noiseStyle = MachineNoiseStyle.Static;
    [Range(0, .18f)] public float noiseOpacity = .11f;
    [Range(2, 24)] public float noiseFramesPerSecond = 20;
    [Header("기계 장비: 가장자리에서 중앙으로 번지는 붉은빛")]
    public bool machineRed = true;
    [Range(0, .25f)] public float machineRedOpacity = .25f;
    public Color machineRedColor = new Color(.65f, .015f, .025f, 1);
    [Header("BPM: 은은한 붉은빛 유지 + 박동에 따른 빛 확산")]
    public bool heartbeat = true;
    [Range(0, .25f)] public float pulseOpacity = .12f;
    [Range(0, .025f)] public float pulseZoom = .002f;
    public float pulseStartBpm = 130;
    public float pulseFullBpm = 200;
    public Color pulseColor = new Color(.72f, .025f, .04f, 1);
}
