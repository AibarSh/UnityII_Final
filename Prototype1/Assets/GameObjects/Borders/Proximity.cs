using UnityEngine;

public class HDRPProximity : MonoBehaviour
{
    public float maxDistance = 5f;

    private Transform cam;
    private Renderer rend;
    private MaterialPropertyBlock block;

    void Start()
    {
        cam = Camera.main.transform;

        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();

        rend.GetPropertyBlock(block);
        block.SetFloat("_MaxDistance", maxDistance);
        rend.SetPropertyBlock(block);
    }

    void Update()
    {

        if (cam == null) cam = Camera.main.transform;

        rend.GetPropertyBlock(block);
        block.SetVector("_PlayerPosition", cam.position);
        rend.SetPropertyBlock(block);
    }
}
