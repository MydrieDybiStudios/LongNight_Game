using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Телефон: если в данный момент звонит входящая «Директива сверху» - перехватывает снятие трубки,
/// иначе открывает обычный список обзвона с плавным наездом камеры на телефонный аппарат.
/// </summary>
public class PhonePanel : MonoBehaviour
{
    public void Begin()
    {
        var dir = FindFirstObjectByType<DirectiveCallManager>(FindObjectsInactive.Include);
        if (dir != null && dir.IsRinging)
        {
            dir.AnswerCall();
            return;
        }

        SoundManager.Play(Sfx.PhonePickup);
        RotaryDialAnimator.NotifyHandsetPickup(true);
        if (ScreenManager.Instance != null) ScreenManager.Instance.FocusPhone(true);
        if (UIManager.Instance != null && UIManager.Instance.dialogue != null)
            UIManager.Instance.dialogue.SetTheme(UIFactory.ObjectTheme.Phone);
        ShowMenu("Вы снимаете трубку. Кому позвонить?");
    }

    void ShowMenu(string prompt)
    {
        var remaining = new List<ContactData>();
        foreach (var c in GameManager.Instance.Case.Contacts)
            if (!GameManager.Instance.WasCalled(c.id)) remaining.Add(c);

        var options = new List<string>();
        foreach (var c in remaining) options.Add(c.displayName);
        options.Add("Положить трубку");
        int hangUp = options.Count - 1;

        if (remaining.Count == 0) prompt = "Все нужные звонки сделаны. Звонить больше некому.";
        UIManager.Instance.dialogue.SetTheme(UIFactory.ObjectTheme.Phone);
        UIManager.Instance.dialogue.Choose("", prompt, options, index =>
        {
            if (index == hangUp)
            {
                SoundManager.Play(Sfx.PhoneHangup);
                RotaryDialAnimator.NotifyHandsetPickup(false);
                if (UIManager.Instance != null && UIManager.Instance.dialogue != null)
                    UIManager.Instance.dialogue.SetTheme(UIFactory.ObjectTheme.Neutral);
                if (ScreenManager.Instance != null) ScreenManager.Instance.FocusPhone(false);
                return;
            }
            Call(remaining[index]);
        }, hangUp);
    }

    void Call(ContactData contact)
    {
        GameManager.Instance.MarkCalled(contact.id);
        RotaryDialAnimator.NotifyDialing();
        SoundManager.Play(Sfx.Ring);
        UIManager.Instance.dialogue.Play(new[]
        {
            "", "Вы набираете номер. " + contact.displayName + ".",
            DialogueBox.Detective, "Прокуратура, следователь Белов. Мне нужно уточнить кое-что по делу.",
            contact.displayName, contact.dialogue
        }, () =>
        {
            GameManager.Instance.AddFact(contact.factId);
            ShowMenu("Кому ещё позвонить?");
        });
    }
}
