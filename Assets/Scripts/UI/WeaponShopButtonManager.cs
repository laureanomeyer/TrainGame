
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class WeaponShopButtonManager : MonoBehaviour
{
    [SerializeField] private StoreManager storeManagerRef;

    [SerializeField] public WeaponInStocSO[] allGameWeapons;

    [Header("Button from HUD")]
    [SerializeField] public GameObject[] shopButtons;
    private List<IWeaponShopButton> buttons = new List<IWeaponShopButton>();

    [Header("Level of progress")]
    [SerializeField] private int level;

    [SerializeField] private Button closeButton;
    [SerializeField] private GameObject[] interacZoneObjects;

    private InteractionZone interacZone;

    void Start()
    {
       PlayerBrain playerAtk = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerBrain>();
       closeButton.onClick.AddListener(CloseButton);

        foreach(var item in interacZoneObjects)
        {
            if (item.activeInHierarchy)
            {
                interacZone = item.GetComponent<InteractionZone>();
            }
        }

        var sessionConfigRef = ServiceLocator.Get<SessionConfig>();
        level = sessionConfigRef.CurrentLevel;

       for (int i = 0; i < shopButtons.Length; i++)
       {
            buttons.Add(shopButtons[i].GetComponent<IWeaponShopButton>());
       }

       for(int i = 0; i < buttons.Count; i++)
       {
            buttons[i].PlayerReference = playerAtk;
            buttons[i].ButtonManager = this;

            buttons[i].SetValues(level);
       }
    }

    private void OnDestroy()
    {
        closeButton.onClick.RemoveListener(CloseButton);
    }

    private void CloseButton()
    {
        interacZone.DeactivateUI();
    }

    public bool TryConsumeGold(float amount)
    {
        return storeManagerRef.TrySpendGold(amount);
    }

    public float ShowPlayerGold()
    {
        return storeManagerRef.GetGold();
    }
}
