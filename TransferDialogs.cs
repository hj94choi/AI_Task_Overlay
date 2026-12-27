using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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
                FileName=$"Codex_Buddy-Settings-{DateTime.Now:yyyyMMdd-HHmmss}.buddy",
                OverwritePrompt=true
            };
        picker.Title=importing?"캐릭터와 알림음 불러오기":"캐릭터와 알림음 내보내기";
        picker.DefaultExt="buddy";
        picker.Filter="Codex Buddy 설정 (*.buddy)|*.buddy";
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
            string name=bundle.Sounds.Clips[index]?.Name??"없음";
            return name.Length>44?name[..28]+"…"+name[^12..]:name;
        }
        string info=$"다음 캐릭터와 알림음을 적용할까요?\n\n캐릭터        {bundle.Pet.Name}\n"+
            $"작업 시작    {Clip(0)}\n작업 완료    {Clip(1)}\n작업 중단    {Clip(2)}\n"+
            $"알림 음량    {bundle.Sounds.Volume}%\n\n"+
            "‘없음’인 동작의 소리는 해제됩니다.\n화면 위치와 Codex 알림 설정은 그대로 유지됩니다.";
        return MessageBox.Show(owner,info,"설정 불러오기",MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }

    internal static bool CanReport(Exception error) => error is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or ExternalException or NotSupportedException or
        OutOfMemoryException or InvalidOperationException;

    public void Finish(bool importing,Exception? error)
    {
        string text=error switch
        {
            null when importing => "캐릭터와 동작별 알림음을 적용했습니다.",
            null => "캐릭터와 알림음을 한 파일에 저장했습니다.\n다른 PC에서 상태 표시를 우클릭하고 ‘설정 불러오기’를 선택하세요.\n개인 이미지와 음원이 포함될 수 있으니 파일을 비공개로 보관하세요.",
            InvalidDataException when importing => "설정 파일이 손상되었거나 호환되지 않습니다. 원래 PC에서 다시 내보내 주세요.",
            InvalidDataException => "캐릭터 또는 알림음 파일을 확인할 수 없습니다. 파일을 다시 지정해 주세요.",
            _ => "파일을 읽거나 저장하지 못했습니다. 파일 경로, 저장 공간과 접근 권한을 확인해 주세요."
        };
        // A modal dialog opens only as part of an explicit menu action.
        MessageBox.Show(owner,text,importing?"설정 불러오기":"설정 내보내기",MessageBoxButtons.OK,
            error==null?MessageBoxIcon.Information:MessageBoxIcon.Warning);
    }
}
