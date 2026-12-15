using UnityEngine;
[System.Serializable]
public class PIDController
{
    public float kp, ki, kd;
    float integral;
    float lastError;

    public float Update(float error)
    {
        integral += error * Time.fixedDeltaTime;

        float derivative = (error - lastError) / Time.fixedDeltaTime;

        float output = kp * error + ki * integral + kd * derivative;

        lastError = error;

        return output;
    }
}
