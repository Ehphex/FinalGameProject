using UnityEngine;
using Version2;

[CreateAssetMenu]
public class CharacterStatStaminaModifierSO : CharacterStatModifier
{
    public override void AffectCharacter(GameObject character, float val)
    {
        Stamina stamina = character.GetComponent<Stamina>();
        if(stamina != null)
        {
            stamina.AddStamina((int)val);
        }
    }
}
