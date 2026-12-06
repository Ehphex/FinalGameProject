using UnityEngine;

public abstract class CharacterStatModifier : ScriptableObject
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public abstract void AffectCharacter(GameObject character, float val);
}
