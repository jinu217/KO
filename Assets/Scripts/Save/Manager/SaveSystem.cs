using System;
using System.IO;
using UnityEngine;

// JSON 파일 저장/불러오기 담당
// - 임시 파일에 먼저 쓰고 교체해서, 저장 도중 종료되어도 기존 세이브가 깨지지 않게 한다.
// - 교체 직전의 정상 세이브를 .bak으로 남겨 두고, 본 파일이 손상되면 백업에서 불러온 뒤 본 파일을 복구한다.
// - 내용이 비었거나 이어하기 씬이 잘못된 파일은 정상 세이브로 인정하지 않는다.
public static class SaveSystem
{
    private static bool legacyMigrationCompleted;

    // 슬롯별 이전 완료 표시. 세이브를 삭제해도 지우지 않아, 예전 원본이 다시 복사되지 않게 한다.
    private static string GetMigratedMarkerPath(string currentDirectory, string slotFileName)
        => Path.Combine(currentDirectory, slotFileName + ".migrated");

    private static void MigrateLegacySaves()
    {
        if (legacyMigrationCompleted) return;
        // 성공·실패와 관계없이 실행 중 한 번만 시도한다 (실패 시 매 경로 호출마다 재시도·경고가 쌓이지 않도록).
        legacyMigrationCompleted = true;
        string current = Application.persistentDataPath;
        string companyDirectory = Path.GetDirectoryName(current);
        // Windows desktop layout: LocalLow/<company>/<product>.
        if (Application.companyName == "DefaultCompany" ||
            string.IsNullOrEmpty(companyDirectory) ||
            !string.Equals(Path.GetFileName(companyDirectory), Application.companyName, StringComparison.OrdinalIgnoreCase))
        { legacyMigrationCompleted = true; return; }
        string legacy = Path.Combine(Path.GetDirectoryName(companyDirectory), "DefaultCompany", Application.productName);
        try
        {
            if (Directory.Exists(legacy))
            {
                Directory.CreateDirectory(current);
                var names = new System.Collections.Generic.HashSet<string>();
                foreach (string source in Directory.GetFiles(legacy, "SaveSlot*.json*"))
                {
                    string name = Path.GetFileName(source);
                    if (name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                    if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) names.Add(name);
                }
                foreach (string name in names)
                {
                    string destination = Path.Combine(current, name);
                    string marker = GetMigratedMarkerPath(current, name);

                    // 이미 이전을 처리한 슬롯은 다시 복사하지 않는다 (이전 후 삭제한 슬롯이 되살아나는 문제 방지).
                    if (File.Exists(marker)) continue;

                    // Never replace a slot already created under the new company name.
                    if (!File.Exists(destination) && !File.Exists(destination + ".bak"))
                    {
                        string source = Path.Combine(legacy, name);
                        if (File.Exists(source)) File.Copy(source, destination, false);
                        if (File.Exists(source + ".bak")) File.Copy(source + ".bak", destination + ".bak", false);
                    }

                    File.WriteAllText(marker, DateTime.UtcNow.ToString("o"));
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SaveSystem] 기존 회사명 세이브 이전 실패: {exception.Message}");
        }
    }

    // 저장 경로
    private static string GetPath(int slot)
    {
        MigrateLegacySaves();
        return Path.Combine(Application.persistentDataPath, $"SaveSlot{slot}.json");
    }

    private static string GetTempPath(int slot) => GetPath(slot) + ".tmp";
    private static string GetBackupPath(int slot) => GetPath(slot) + ".bak";

    // 저장 (성공 여부 반환)
    public static bool Save(int slot, SaveFile saveFile)
    {
        string path = GetPath(slot);
        string tempPath = GetTempPath(slot);
        string backupPath = GetBackupPath(slot);

        if (!IsValid(saveFile))
        {
            Debug.LogError($"[SaveSystem] 슬롯 {slot} 저장 취소: 저장할 데이터가 올바르지 않습니다.");
            return false;
        }

        try
        {
            string json = JsonUtility.ToJson(saveFile, true);
            File.WriteAllText(tempPath, json);

            // 정상으로 읽히는 본 파일만 백업한다. 손상된 본 파일로 정상 백업을 덮어쓰지 않기 위함.
            // WebGL 등에서도 동작하도록 File.Replace 대신 복사/이동만 사용한다.
            if (File.Exists(path))
            {
                if (TryRead(path) != null)
                    File.Copy(path, backupPath, true);
                File.Delete(path);
            }

            File.Move(tempPath, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveSystem] 슬롯 {slot} 저장 실패: {e.Message}");

            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (Exception) { }

            return false;
        }
    }

    // 불러오기 (본 파일과 백업 모두 실패하면 null)
    public static SaveFile Load(int slot)
    {
        string path = GetPath(slot);
        string backupPath = GetBackupPath(slot);

        SaveFile file = TryRead(path);
        if (file != null)
            return file;

        file = TryRead(backupPath);
        if (file == null)
            return null;

        Debug.LogWarning($"[SaveSystem] 슬롯 {slot} 세이브가 손상되어 백업에서 불러왔습니다.");

        // 본 파일도 백업 내용으로 되살려, 다음 저장 때 정상 백업이 사라지지 않게 한다.
        try
        {
            File.Copy(backupPath, path, true);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSystem] 슬롯 {slot} 본 파일 복구 실패: {e.Message}");
        }

        return file;
    }

    private static SaveFile TryRead(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            SaveFile file = JsonUtility.FromJson<SaveFile>(json);
            if (!IsValid(file))
            {
                Debug.LogWarning($"[SaveSystem] 세이브 내용이 올바르지 않습니다 ({path}).");
                return null;
            }

            return file;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSystem] 세이브 파일을 읽지 못했습니다 ({path}): {e.Message}");
            return null;
        }
    }

    // 필수 데이터와 이어하기 씬이 올바른지 확인
    private static bool IsValid(SaveFile file)
    {
        if (file == null || file.persistent == null || file.run == null)
            return false;

        string scene = file.persistent.nextStage;
        return !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);
    }

    // 삭제
    public static void Delete(int slot)
    {
        foreach (string path in new[] { GetPath(slot), GetBackupPath(slot), GetTempPath(slot) })
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    // 저장 여부
    public static bool HasSave(int slot)
    {
        return File.Exists(GetPath(slot)) || File.Exists(GetBackupPath(slot));
    }
}
