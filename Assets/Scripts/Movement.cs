using UnityEngine;

public class Movement : MonoBehaviour
{
    public float speed = 5f;

    void Update()
    {
        float direction = Input.GetAxis("Vertical");
        transform.position = transform.position + transform.forward * speed * direction * Time.deltaTime;
    }
}
