using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static Codex_Buddy.UiLanguage;

namespace Codex_Buddy;

internal interface ITransferDialogs
{
    string? Choose(bool importing);
    bool Confirm(TransferBundle bundle);
    void Finish(bool importing,Exception? error);
}

internal sealed class TransferDialogs(Form owner) : ITransferDialogs
{
    public string? Choose(bool importing)
    {
        using FileDialog picker=importing
            ? new OpenFileDialog {CheckFileExists=true,Multiselect=false}
            : new SaveFileDialog {
                FileName=$"AI_Task_Overlay-Settings-{DateTime.Now:yyyyMMdd-HHmmss}.buddy",
                OverwritePrompt=true
            };
        picker.Title="AI Task Overlay · "+(importing?ImportTitle:ExportTitle);
        picker.DefaultExt="buddy";
        picker.Filter="AI Task Overlay "+T("설정","settings","設定")+" (*.buddy)|*.buddy";
        picker.AddExtension=true;
        picker.AddToRecent=false;
        picker.RestoreDirectory=true;
        picker.DereferenceLinks=false;
        return picker.ShowDialog(owner)==DialogResult.OK?picker.FileName:null;
    }

    public bool Confirm(TransferBundle bundle)
    {
        string Clip(int index)
        {
            string name=bundle.Sounds.Clips[index]?.Name??None;
            return name.Length>44?name[..28]+"…"+name[^12..]:name;
        }
        static string Toggle(bool value)=>value?T("켜짐","On","オン"):T("꺼짐","Off","オフ");
        string display=bundle.Options is { } o
            ? $"{PetSize}    {Overlay.Sizes[o.Size]}\n{AlwaysOnTop}    {Toggle(o.AlwaysOnTop)}\n"+
              $"{ReduceMotion}    {Toggle(o.Still)}\n{CodexSounds}    {Toggle(o.CodexSound)}\n"+
              Overlay.BadgePositionTitle+"    "+(o.BadgePosition is int side
                ? Overlay.BadgePositionName(side) : T("현재 설정 유지","Keep current setting","現在の設定を維持"))+"\n\n"
            : T("이전 버전 파일입니다. 표시 설정과 Codex 알림 소리는 유지됩니다.",
                "This older file will leave display settings and Codex sounds unchanged.",
                "旧バージョンのファイルです。表示設定と Codex の通知音は変わりません。")+"\n\n";
        string info=T("다음 설정을 적용할까요?","Apply these settings?","次の設定を適用しますか？")+"\n\n"+
            T("캐릭터","Character","キャラクター")+"    "+bundle.Pet.Name+"\n"+display;
        for(int i=0;i<3;i++)info+=CharacterSounds.CueLabel(i)+"    "+Clip(i)+"\n";
        info+=T("알림 음량","Alert volume","通知音量")+$"    {bundle.Sounds.Volume}%\n\n"+
            T("‘없음’인 동작의 소리는 해제됩니다.\n이 PC의 화면 위치와 Codex 배너 설정은 유지됩니다.",
              "Events marked “None” will be silent.\nThe screen position and Codex banner settings on this PC will stay the same.",
              "「なし」の項目は無音になります。\nこの PC での表示位置と Codex のバナー設定は変わりません。");
        return MessageBox.Show(owner,info,ImportTitle,MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }

    internal static bool CanReport(Exception error) => error is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or ExternalException or NotSupportedException or
        OutOfMemoryException or InvalidOperationException;

    public void Finish(bool importing,Exception? error)
    {
        string text=error switch
        {
            null when importing => T("설정을 적용했습니다.\nCodex 알림음 변경이 반영되지 않으면 Codex를 다시 시작하세요.",
                "Settings applied.\nIf the sound hasn’t changed, restart Codex.",
                "設定を適用しました。\n通知音の変更が反映されない場合は Codex を再起動してください。"),
            null => T("캐릭터와 알림 설정을 저장했습니다. 상태 표시의 방향은 포함하고 화면 좌표는 제외했습니다.\n다른 PC에서 상태 표시를 우클릭하고 ‘설정 불러오기’를 선택하세요.\n개인 이미지와 음원이 포함될 수 있으니 파일을 비공개로 보관하세요.",
                "Character and sound settings saved. The file includes where the label appears relative to the character. Screen coordinates stay on this PC.\nOn the other PC, right-click the status label and choose “Import settings”.\nKeep this file private. It may contain your images and audio.",
                "キャラクターと通知音の設定を保存しました。キャラクターに対するステータスの位置は含まれますが、画面上の座標は含まれません。\n別の PC でステータスを右クリックし、「設定を読み込む」を選んでください。\n個人の画像や音声が含まれる場合があるため、ファイルは公開しないでください。"),
            InvalidDataException when importing => T("설정 파일이 손상되었거나 호환되지 않습니다. 원래 PC에서 다시 내보내 주세요.",
                "The settings file is damaged or incompatible. Export it again on the original PC.",
                "設定ファイルが破損しているか、互換性がありません。元の PC でもう一度書き出してください。"),
            InvalidDataException => T("캐릭터 또는 알림음 파일을 확인할 수 없습니다. 파일을 다시 지정해 주세요.",
                "Couldn’t verify a character or sound file. Choose the files again.",
                "キャラクターまたは通知音のファイルを確認できません。もう一度選択してください。"),
            _ => T("파일을 읽거나 저장하지 못했습니다. 파일 경로, 저장 공간과 접근 권한을 확인해 주세요.",
                "Couldn’t read or save the file. Check the path, free space and permissions.",
                "ファイルを読み込むか保存することができませんでした。パス、空き容量、アクセス権を確認してください。")
        };
        // A modal dialog opens only as part of an explicit menu action.
        MessageBox.Show(owner,text,importing?ImportTitle:ExportTitle,MessageBoxButtons.OK,
            error==null?MessageBoxIcon.Information:MessageBoxIcon.Warning);
    }
}
